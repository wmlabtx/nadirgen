using Microsoft.Data.Sqlite;
using nadirgen;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace tests;

[TestClass]
[DoNotParallelize]
[OSCondition(OperatingSystems.Windows)]
public class MainWindowTests
{
    private const string InteractiveVariable = "NADIRGEN_UI";

    private static void RunOnStaThread(Action<TestWorkspace> body, TimeSpan timeout, bool onTestBase = false)
    {
        Exception? error = null;
        var thread = new Thread(() => {
            try {
                using var workspace = onTestBase ? TestWorkspace.TestBase() : TestWorkspace.CopyOfTestData();
                body(workspace);
            }
            catch (Exception exception) {
                error = exception;
            }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.IsTrue(thread.Join(timeout), "UI thread did not finish");
        if (error is not null) {
            ExceptionDispatchInfo.Capture(error).Throw();
        }
    }

    private static async Task WaitFor(Func<bool> condition, string what)
    {
        var waiting = Stopwatch.StartNew();
        while (!condition()) {
            if (waiting.Elapsed > TimeSpan.FromMinutes(1)) {
                throw new TimeoutException($"Timeout waiting for {what}");
            }

            await Task.Delay(50);
        }
    }

    private sealed record TipInfo(string? Text, int ImageSize, int Delay);

    private sealed record TagStrips(string[] Left, string[] Right, TipInfo[] LeftTips, byte[]? Stored, byte[]? Decrypted, string[] Descriptions);

    private static TipInfo Describe(FrameworkElement element)
    {
        if (element.ToolTip is not ToolTip { Content: Grid grid }) {
            return new TipInfo(null, 0, -1);
        }

        var image = grid.Children.OfType<Image>().FirstOrDefault();
        var text = grid.Children.OfType<OutlinedText>().FirstOrDefault();
        return new TipInfo(
            text?.Text,
            image?.Source is BitmapSource bitmap ? bitmap.PixelWidth : 0,
            ToolTipService.GetInitialShowDelay(element));
    }

    private static TagStrips ReadTagStrips(string tags)
    {
        TagStrips? result = null;
        RunOnStaThread(workspace => {
            if (workspace.ImageCount < 3) {
                Assert.Inconclusive("tests/database has fewer than 3 images, run MineralsTests first");
            }

            using var minerals = workspace.CreateMinerals();
            minerals.Load(null);
            foreach (var hash in minerals.GetAllHashes()) {
                minerals.SetTags(minerals.GetImg(hash), tags);
            }

            var window = new MainWindow(minerals);
            var boxLeft = (Image)window.FindName("BoxLeft");
            var boxRight = (Image)window.FindName("BoxRight");
            var stripLeft = (StackPanel)window.FindName("TagsLeft");
            var stripRight = (StackPanel)window.FindName("TagsRight");
            string[] left = [], right = [];
            TipInfo[] leftTips = [];
            Exception? failure = null;

            window.Loaded += async (_, _) => {
                try {
                    await WaitFor(() => boxLeft.Source is not null && boxRight.Source is not null, "pictures");
                    string Text(UIElement element) => element is Border { Child: TextBlock chip } ? chip.Text : ((TextBlock)element).Text;
                    left = stripLeft.Children.Cast<UIElement>().Select(Text).ToArray();
                    right = stripRight.Children.Cast<UIElement>().Select(Text).ToArray();
                    leftTips = stripLeft.Children.Cast<FrameworkElement>().Select(Describe).ToArray();
                }
                catch (Exception exception) {
                    failure = exception;
                }
                finally {
                    window.Close();
                }
            };
            window.Closed += (_, _) => Dispatcher.CurrentDispatcher.InvokeShutdown();
            window.Show();
            Dispatcher.Run();
            if (failure is not null) {
                ExceptionDispatchInfo.Capture(failure).Throw();
            }

            byte[]? stored = null;
            using (var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = workspace.DatabasePath, Pooling = false }.ToString())) {
                connection.Open();
                using var select = connection.CreateCommand();
                select.CommandText = "SELECT thumbnail FROM tags WHERE code = 'Ba'";
                stored = select.ExecuteScalar() as byte[];
            }

            var info = minerals.GetTagInfo(["Ba", "H"], null);
            result = new TagStrips(left, right, leftTips, stored, minerals.GetTagThumbnail("Ba"), [info["Ba"].Description, info["H"].Description]);
        }, TimeSpan.FromMinutes(3));

        return result!;
    }

    [TestMethod]
    public void MainWindow_ShowsTags()
    {
        var strips = ReadTagStrips("BaH");
        CollectionAssert.AreEqual(new[] { "Ba", "H", AppConsts.AddTagSymbol }, strips.Left);
        CollectionAssert.AreEqual(new[] { "Ba", "H", AppConsts.AddTagSymbol }, strips.Right);
        Assert.AreEqual(new TipInfo(strips.Descriptions[0], Minerals.TagThumbnailSize, 0), strips.LeftTips[0]);
        Assert.AreEqual(new TipInfo(strips.Descriptions[1], Minerals.TagThumbnailSize, 0), strips.LeftTips[1]);

        byte[] jpegSignature = [0xFF, 0xD8, 0xFF];
        Assert.IsNotNull(strips.Stored);
        Assert.IsFalse(strips.Stored.AsSpan().StartsWith(jpegSignature));
        Assert.IsNotNull(strips.Decrypted);
        Assert.IsTrue(strips.Decrypted.AsSpan().StartsWith(jpegSignature));

        var none = ReadTagStrips(string.Empty);
        CollectionAssert.AreEqual(new[] { AppConsts.AddTagSymbol }, none.Left);
        CollectionAssert.AreEqual(new[] { AppConsts.AddTagSymbol }, none.Right);
        Assert.AreEqual(new TipInfo(null, 0, -1), none.LeftTips[0]);
    }

    [TestMethod]
    public void MainWindow_TagPicker()
    {
        RunOnStaThread(workspace => {
            if (workspace.ImageCount < 6) {
                Assert.Inconclusive("tests/database has fewer than 6 images, run MineralsTests first");
            }

            using var minerals = workspace.CreateMinerals();
            minerals.Load(null);
            var hashes = minerals.GetAllHashes().Order().ToArray();
            for (var i = 0; i < hashes.Length; i++) {
                minerals.SetTags(minerals.GetImg(hashes[i]), i < 3 ? "Br" : i < 5 ? "H" : i < 6 ? "Ba" : string.Empty);
            }

            var popular = minerals.GetTagsByPopularity();
            CollectionAssert.AreEqual(new[] { "Br", "H", "Ba" }, popular.Take(3).Select(tag => tag.Code).ToArray());
            CollectionAssert.AreEqual(new[] { 3, 2, 1 }, popular.Take(3).Select(tag => tag.Count).ToArray());
            Assert.IsTrue(popular.Skip(3).All(tag => tag.Count == 0));

            Assert.IsTrue(minerals.SetLeftPanel(hashes[0]));
            Assert.IsTrue(minerals.SetRightPanel(hashes[6]));
            var window = new MainWindow(minerals);
            var createPicker = typeof(MainWindow).GetMethod("CreateTagPicker", BindingFlags.NonPublic | BindingFlags.Instance)!;
            var picker = (TagPickerWindow)createPicker.Invoke(window, [0])!;
            var tiles = ((UniformGrid)((ScrollViewer)picker.Content).Content).Children.Cast<Button>().ToArray();
            CollectionAssert.AreEqual(popular.Skip(1).Select(tag => tag.Code).Append(null).ToArray(), tiles.Select(tile => (string?)tile.Tag).ToArray());

            tiles[0].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.AreEqual("H", picker.SelectedCode);
            Assert.IsTrue(minerals.AddTag(0, picker.SelectedCode!));
            Assert.IsFalse(minerals.AddTag(0, "H"));
            Assert.AreEqual("BrH", minerals.GetPanel(0)!.Value.Img.Tags);
            Assert.AreEqual("BrH", minerals.GetImg(hashes[0]).Tags);

            var other = (TagPickerWindow)createPicker.Invoke(window, [1])!;
            var newTag = ((UniformGrid)((ScrollViewer)other.Content).Content).Children.Cast<Button>().Last();
            newTag.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.IsTrue(other.NewTagRequested);
            Assert.IsNull(other.SelectedCode);
            window.Close();
        }, TimeSpan.FromMinutes(3));
    }

    [TestMethod]
    public void MainWindow_NewTag()
    {
        RunOnStaThread(workspace => {
            if (workspace.ImageCount < 2) {
                Assert.Inconclusive("tests/database has fewer than 2 images, run MineralsTests first");
            }

            using var minerals = workspace.CreateMinerals();
            minerals.Load(null);
            var hashes = minerals.GetAllHashes().Order().ToArray();
            minerals.SetTags(minerals.GetImg(hashes[0]), string.Empty);
            Assert.IsTrue(minerals.SetLeftPanel(hashes[0]));
            Assert.IsTrue(minerals.SetRightPanel(hashes[1]));

            var window = new MainWindow(minerals);
            var create = typeof(MainWindow).GetMethod("CreateNewTagDialog", BindingFlags.NonPublic | BindingFlags.Instance)!;
            var apply = typeof(MainWindow).GetMethod("ApplyNewTag", BindingFlags.NonPublic | BindingFlags.Instance)!;
            var dialog = (NewTagWindow)create.Invoke(window, [0])!;
            Assert.IsFalse(dialog.OkButton.IsEnabled);

            dialog.CodeBox.Text = "ba";
            Assert.AreEqual("Ba", dialog.Code);
            Assert.IsFalse(dialog.OkButton.IsEnabled);
            Assert.AreSame(NewTagWindow.ErrorBrush, dialog.CodeBox.Background);

            dialog.CodeBox.Text = "1";
            Assert.IsFalse(dialog.OkButton.IsEnabled);

            dialog.CodeBox.Text = "zN";
            Assert.AreEqual("Zn", dialog.Code);
            Assert.IsTrue(dialog.OkButton.IsEnabled);
            Assert.AreNotSame(NewTagWindow.ErrorBrush, dialog.CodeBox.Background);

            dialog.DescriptionBox.Text = " zinc ";
            dialog.OkButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.IsTrue(dialog.Accepted);
            apply.Invoke(window, [0, dialog]);

            Assert.IsTrue(minerals.HasTag("Zn"));
            Assert.AreEqual("Zn", minerals.GetPanel(0)!.Value.Img.Tags);
            Assert.IsFalse(minerals.CreateTag("Zn", "again", dialog.Thumbnail));
            using var reloaded = workspace.CreateMinerals();
            reloaded.Load(null);
            var info = reloaded.GetTagInfo(["Zn"], null)["Zn"];
            Assert.AreEqual("zinc", info.Description);
            Assert.AreSequenceEqual(dialog.Thumbnail, info.Thumbnail!);
            window.Close();
        }, TimeSpan.FromMinutes(3));
    }

    [TestMethod]
    public void MainWindow_MiddleClickRemovesTag()
    {
        RunOnStaThread(workspace => {
            if (workspace.ImageCount < 2) {
                Assert.Inconclusive("tests/database has fewer than 2 images, run MineralsTests first");
            }

            using var minerals = workspace.CreateMinerals();
            minerals.Load(null);
            var hashes = minerals.GetAllHashes().Order().ToArray();
            minerals.SetTags(minerals.GetImg(hashes[0]), "BaHBr");
            Assert.IsTrue(minerals.SetLeftPanel(hashes[0]));
            Assert.IsTrue(minerals.SetRightPanel(hashes[1]));

            var window = new MainWindow(minerals);
            var strip = (StackPanel)window.FindName("TagsLeft");
            var draw = typeof(MainWindow).GetMethod("DrawTags", BindingFlags.NonPublic | BindingFlags.Instance)!;
            draw.Invoke(window, [strip, "BaHBr"]);
            string[] Chips() => strip.Children.Cast<Border>().Select(chip => ((TextBlock)chip.Child).Text).ToArray();
            void Click(int chip, MouseButton button) => strip.Children[chip].RaiseEvent(
                new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, button) { RoutedEvent = UIElement.MouseUpEvent });

            Click(1, MouseButton.Left);
            Assert.AreEqual("BaHBr", minerals.GetImg(hashes[0]).Tags);

            Click(1, MouseButton.Middle);
            Assert.AreEqual("BaBr", minerals.GetImg(hashes[0]).Tags);
            Assert.AreEqual("BaBr", minerals.GetPanel(0)!.Value.Img.Tags);
            CollectionAssert.AreEqual(new[] { "Ba", "Br", AppConsts.AddTagSymbol }, Chips());
            Assert.IsTrue(minerals.HasTag("H"));
            Assert.IsFalse(minerals.RemoveTag(0, "H"));
            window.Close();
        }, TimeSpan.FromMinutes(3));
    }

    [TestMethod]
    public void MainWindow_DeleteMarksImage()
    {
        var signs = new List<string>();
        var greens = new List<int>();
        var signColors = new List<Color>();
        bool removed = false, stillFirst = true;
        RunOnStaThread(workspace => {
            if (workspace.ImageCount < 3) {
                Assert.Inconclusive("tests/database has fewer than 3 images, run MineralsTests first");
            }

            using var minerals = workspace.CreateMinerals();
            var window = new MainWindow(minerals);
            var labelLeft = (TextBlock)window.FindName("LabelLeft");
            var boxLeft = (Image)window.FindName("BoxLeft");
            var boxRight = (Image)window.FindName("BoxRight");
            var delete = typeof(MainWindow).GetMethod("ImgPanelDeleteLeft", BindingFlags.Instance | BindingFlags.NonPublic)!;
            Exception? failure = null;

            window.Loaded += async (_, _) => {
                try {
                    await WaitFor(() => boxLeft.Source is not null && boxRight.Source is not null, "pictures");
                    var hash = minerals.GetPanel(0)!.Value.Hash;
                    for (var level = 1; level <= 3; level++) {
                        delete.Invoke(window, null);
                        var prefix = $"{new string(AppConsts.CharRecycled, level)} ";
                        await WaitFor(() => labelLeft.Text.StartsWith(prefix), $"{level} sign(s)");
                        stillFirst &= minerals.GetPanel(0)!.Value.Hash == hash;
                        signs.Add(labelLeft.Text.Split('\n')[0]);
                        greens.Add(((SolidColorBrush)labelLeft.Background).Color.G);
                        signColors.Add(((SolidColorBrush)((Run)labelLeft.Inlines.FirstInline).Foreground).Color);
                    }

                    delete.Invoke(window, null);
                    await WaitFor(() => !minerals.ContainsImg(hash) && !labelLeft.Text.StartsWith(AppConsts.CharRecycled.ToString()), "removal");
                    removed = true;
                }
                catch (Exception exception) {
                    failure = exception;
                }
                finally {
                    window.Close();
                }
            };
            window.Closed += (_, _) => Dispatcher.CurrentDispatcher.InvokeShutdown();
            window.Show();
            Dispatcher.Run();
            if (failure is not null) {
                ExceptionDispatchInfo.Capture(failure).Throw();
            }
        }, TimeSpan.FromMinutes(3));

        Assert.IsTrue(stillFirst, "the deleted image left the left panel before it was removed");
        Assert.HasCount(3, signs);
        for (var level = 1; level <= 3; level++) {
            StringAssert.StartsWith(signs[level - 1], new string(AppConsts.CharRecycled, level) + " ");
            Assert.DoesNotContain(new string(AppConsts.CharRecycled, level + 1), signs[level - 1]);
        }

        Assert.IsTrue(greens[0] > greens[1] && greens[1] > greens[2], $"red is not getting stronger: {string.Join(", ", greens)}");
        Assert.AreEqual(signColors[0], signColors[1]);
        Assert.AreNotEqual(signColors[1], signColors[2]);
        Assert.IsTrue(removed, "the image was not removed by the fourth deletion");
    }

    [TestMethod]
    public void MainWindow_ShowsTestData()
    {
        var interactive = Debugger.IsAttached || Environment.GetEnvironmentVariable(InteractiveVariable) == "1";
        int imageCount = 0;
        bool leftShown = false, rightShown = false;
        string? status = null, labelLeft = null, labelRight = null;
        RunOnStaThread(workspace => {
            imageCount = workspace.ImageCount;
            if (imageCount < 2) {
                Assert.Inconclusive("tests/database has fewer than 2 images, run MineralsTests first");
            }

            using var minerals = workspace.CreateMinerals();
            var window = new MainWindow(minerals);
            var waiting = Stopwatch.StartNew();
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
            timer.Tick += (_, _) => {
                var left = (Image)window.FindName("BoxLeft");
                var right = (Image)window.FindName("BoxRight");
                if ((left.Source is null || right.Source is null) && waiting.Elapsed < TimeSpan.FromMinutes(1)) {
                    return;
                }

                timer.Stop();
                leftShown = left.Source is not null;
                rightShown = right.Source is not null;
                status = ((TextBlock)window.FindName("Status")).Text;
                labelLeft = ((TextBlock)window.FindName("LabelLeft")).Text;
                labelRight = ((TextBlock)window.FindName("LabelRight")).Text;
                if (!interactive) {
                    window.Close();
                }
            };
            window.Loaded += (_, _) => timer.Start();
            window.Closed += (_, _) => Dispatcher.CurrentDispatcher.InvokeShutdown();
            window.Show();
            Dispatcher.Run();
        }, interactive ? Timeout.InfiniteTimeSpan : TimeSpan.FromMinutes(3), onTestBase: true);

        Assert.IsTrue(leftShown, "left picture is not shown");
        Assert.IsTrue(rightShown, "right picture is not shown");
        Assert.MatchesRegex($@"^\d+/\d+/{imageCount} ", status!);
        Assert.MatchesRegex(@"^[a-z0-9]{4}\.[a-z]+ ×\d+", labelLeft!.Trim());
        Assert.MatchesRegex(@"^[a-z0-9]{4}\.[a-z]+ ×\d+", labelRight!.Trim());
        Assert.HasCount(2, labelLeft.Trim().Split('\n'));
        Assert.HasCount(2, labelRight.Trim().Split('\n'));
    }
}
