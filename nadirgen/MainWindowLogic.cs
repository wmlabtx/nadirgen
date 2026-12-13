using System.Text;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using System.Drawing;
using System.IO;
using System.Text.RegularExpressions;
using System.Runtime.Versioning;

namespace nadirgen;

public sealed partial class MainWindow
{
    private double _picsMaxWidth;
    private double _picsMaxHeight;
    private double _labelMaxHeight;
    private double _tagsMaxHeight;
    private Dictionary<string, (string Description, BitmapSource? Thumbnail)> _tagInfo = [];

    [SupportedOSPlatform("windows6.1")]
    private readonly System.Windows.Forms.NotifyIcon _notifyIcon = new();

    private Progress<string>? _progress;

    [SupportedOSPlatform("windows6.1")]
    private async void WindowLoaded()
    {
        BoxLeft.MouseDown += PictureLeftBoxMouseClick;
        BoxRight.MouseDown += PictureRightBoxMouseClick;
        LabelLeft.MouseDown += ButtonLeftNextMouseClick;
        LabelRight.MouseDown += ButtonRightNextMouseClick;

        Left = SystemParameters.WorkArea.Left + AppConsts.WindowMargin;
        Top = SystemParameters.WorkArea.Top + AppConsts.WindowMargin;
        Width = SystemParameters.WorkArea.Width - AppConsts.WindowMargin * 2;
        Height = SystemParameters.WorkArea.Height - AppConsts.WindowMargin * 2;
        Left = SystemParameters.WorkArea.Left + (SystemParameters.WorkArea.Width - AppConsts.WindowMargin - Width) / 2;
        Top = SystemParameters.WorkArea.Top + (SystemParameters.WorkArea.Height - AppConsts.WindowMargin - Height) / 2;

        _picsMaxWidth = Grid.ActualWidth;
        _labelMaxHeight = LabelLeft.ActualHeight;
        _tagsMaxHeight = TagsLeft.ActualHeight;
        _picsMaxHeight = Grid.ActualHeight - _labelMaxHeight - _tagsMaxHeight;

        _notifyIcon.Icon = new Icon(Path.Combine(AppContext.BaseDirectory, "app.ico"));
        _notifyIcon.Visible = false;
        _notifyIcon.DoubleClick +=
            delegate
            {
                Show();
                WindowState = WindowState.Normal;
                _notifyIcon.Visible = false;
                RedrawCanvas();
            };

        _progress = new Progress<string>(message => Status.Text = message);

        var minerals = _minerals;
        if (minerals is null) {
            Status.Text = _problem ?? "no data";
            return;
        }

        await Task.Run(() => { minerals.Load(_progress); }).ConfigureAwait(true);
        await PrepareTagsAsync(minerals);
        await FindAsync(minerals, null);

        DrawCanvas();
    }

    [SupportedOSPlatform("windows6.1")]
    private void OnStateChanged()
    {
        if (WindowState != WindowState.Minimized) {
            return;
        }

        Hide();
        _notifyIcon.Visible = true;
    }

    private async Task FindAsync(Minerals minerals, string? hash)
    {
        await Task.Run(() =>
        {
            minerals.Find(hash, _progress);
            foreach (var (code, info) in minerals.GetPanelTagInfo(_progress)) {
                _tagInfo.TryAdd(code, (info.Description, DecodeThumbnail(info.Thumbnail)));
            }
        }).ConfigureAwait(true);
    }

    private async Task PrepareTagsAsync(Minerals minerals)
    {
        await Task.Run(() =>
        {
            _tagInfo = minerals.GetAllTagInfo(_progress)
                .ToDictionary(pair => pair.Key, pair => (pair.Value.Description, DecodeThumbnail(pair.Value.Thumbnail)));
        }).ConfigureAwait(true);

        // the first popup creates a layered window and loads fonts, which repaints the whole window
        var sample = _tagInfo.Values.FirstOrDefault(info => info.Thumbnail is not null);
        if (CreateTagToolTip(sample.Description ?? string.Empty, sample.Thumbnail) is { } toolTip) {
            toolTip.Opacity = 0;
            toolTip.PlacementTarget = this;
            toolTip.IsOpen = true;
            await Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.ContextIdle);
            toolTip.IsOpen = false;
        }
    }

    private static BitmapSource? DecodeThumbnail(byte[]? png)
    {
        if (png is null) {
            return null;
        }

        var frame = BitmapFrame.Create(new MemoryStream(png), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        frame.Freeze();
        return frame;
    }

    private static System.Windows.Controls.ToolTip? CreateTagToolTip(string description, BitmapSource? thumbnail)
    {
        if (thumbnail is null && description.Length == 0) {
            return null;
        }

        var content = new System.Windows.Controls.Grid();
        if (thumbnail is not null) {
            content.Children.Add(new System.Windows.Controls.Image {
                Source = thumbnail,
                Width = Minerals.TagThumbnailSize,
                Height = Minerals.TagThumbnailSize,
                Stretch = System.Windows.Media.Stretch.Fill
            });
        }

        if (description.Length > 0) {
            content.Children.Add(new OutlinedText {
                Text = description,
                MaxWidth = Minerals.TagThumbnailSize,
                VerticalAlignment = VerticalAlignment.Bottom,
                HorizontalAlignment = HorizontalAlignment.Center
            });
        }

        return new System.Windows.Controls.ToolTip {
            Content = content,
            Background = System.Windows.Media.Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(0),
            HasDropShadow = false
        };
    }

    private async void ImportClick()
    {
        var minerals = _minerals;
        if (minerals is null) {
            return;
        }

        DrawCanvas();
        await Task.Run(() => { minerals.Import(_progress); }).ConfigureAwait(true);
        EnableElements();
    }

    private void ExportClick()
    {
        ImgPanelExport();
    }

    private void PictureLeftBoxMouseClick()
    {
        ImgPanelDeleteLeft();
    }

    private void PictureRightBoxMouseClick()
    {
        ImgPanelDeleteRight();
    }

    private async void ImgPanelConfirm(int id)
    {
        var minerals = _minerals;
        if (minerals?.GetPanel(id) is null) {
            return;
        }

        DisableElements();
        //minerals.Confirm(_progress);
        await Task.Run(() => { minerals.Confirm(id, DateTime.Now); }).ConfigureAwait(true);
        await FindAsync(minerals, null);
        DrawCanvas();
        EnableElements();
    }

    private void ButtonLeftNextMouseClick()
    {
        ImgPanelConfirm(0);
    }

    private void ButtonRightNextMouseClick()
    {
        ImgPanelConfirm(1);
    }

    private void DisableElements()
    {
        ElementsEnable(false);
    }

    private void EnableElements()
    {
        ElementsEnable(true);
    }

    private void ElementsEnable(bool enabled)
    {
        foreach (System.Windows.Controls.MenuItem item in Menu.Items) {
            item.IsEnabled = enabled;
        }

        Status.IsEnabled = enabled;
        BoxLeft.IsEnabled = enabled;
        BoxRight.IsEnabled = enabled;
        LabelLeft.IsEnabled = enabled;
        LabelRight.IsEnabled = enabled;
    }

    private void DrawCanvas()
    {
        var minerals = _minerals;
        if (minerals is null) {
            return;
        }

        var panels = new Panel?[2];
        panels[0] = minerals.GetPanel(0);
        panels[1] = minerals.GetPanel(1);
        if (panels[0] == null || panels[1] == null) {
            return;
        }

        var pBoxes = new[] { BoxLeft, BoxRight };
        var pLabels = new[] { LabelLeft, LabelRight };
        var pTags = new[] { TagsLeft, TagsRight };

        for (var index = 0; index < 2; index++) {
            var ix = panels[index]!.Value;

            pBoxes[index].Source = ix.Picture?.ToImageSource();

            var sb = new StringBuilder();
            sb.Append($"{ix.Hash[..4]}.{ix.Extension}");
            sb.Append($" ×{ix.Img.Counter}  ");
            sb.Append($"{Helper.SizeToString(ix.Size)} ");
            sb.Append($"({ix.DisplayWidth}x{ix.DisplayHeight})");
            sb.AppendLine();

            sb.Append($"{Helper.TimeIntervalToString(DateTime.Now.Subtract(ix.Img.LastView))} ago ");
            var dateTime = ix.Taken;
            if (dateTime != null) {
                sb.Append($"[{dateTime.Value.ToShortDateString()}] ");
            }

            sb.Append(ix.MetaData);

            var recycled = ix.Img.Recycled;
            pLabels[index].Inlines.Clear();
            if (recycled > 0) {
                pLabels[index].Inlines.Add(new System.Windows.Documents.Run($"{new string(AppConsts.CharRecycled, recycled)} ") {
                    Foreground = new System.Windows.Media.SolidColorBrush(
                        recycled >= 3
                            ? System.Windows.Media.Color.FromRgb(110, 0, 0)
                            : System.Windows.Media.Color.FromRgb(210, 0, 0))
                });
            }

            pLabels[index].Inlines.Add(new System.Windows.Documents.Run(sb.ToString()));

            var t = recycled > 0
                ? (byte)(240 - 55 * recycled)
                : (byte)Math.Round(255.0 * (1.0 - Math.Min(ix.Img.Counter, 100) / 100.0));
            pLabels[index].Background = new System.Windows.Media.SolidColorBrush(
                recycled > 0
                    ? System.Windows.Media.Color.FromRgb(255, t, t)
                    : System.Windows.Media.Color.FromRgb(t, 255, t));

            DrawTags(pTags[index], ix.Img.Tags);
        }

        RedrawCanvas();
    }

    private void DrawTags(System.Windows.Controls.Panel strip, string tags)
    {
        strip.Children.Clear();
        var index = ReferenceEquals(strip, TagsLeft) ? 0 : 1;
        foreach (Match match in TagRegex().Matches(tags)) {
            var code = match.Value;
            var chip = new System.Windows.Controls.Border {
                Background = new System.Windows.Media.SolidColorBrush(TagColor(code)),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(6, 1, 6, 1),
                Margin = new Thickness(2),
                Child = new System.Windows.Controls.TextBlock {
                    Text = code,
                    FontWeight = FontWeights.SemiBold,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
            if (_tagInfo.TryGetValue(code, out var info) && CreateTagToolTip(info.Description, info.Thumbnail) is { } toolTip) {
                chip.ToolTip = toolTip;
                System.Windows.Controls.ToolTipService.SetInitialShowDelay(chip, 0);
                System.Windows.Controls.ToolTipService.SetBetweenShowDelay(chip, 0);
                System.Windows.Controls.ToolTipService.SetShowDuration(chip, int.MaxValue);
                System.Windows.Controls.ToolTipService.SetPlacement(chip, System.Windows.Controls.Primitives.PlacementMode.Relative);
                chip.MouseMove += (_, e) =>
                {
                    var position = e.GetPosition(chip);
                    toolTip.HorizontalOffset = position.X + 12;
                    toolTip.VerticalOffset = position.Y + 18;
                };
            }

            chip.MouseUp += (_, e) =>
            {
                if (e.ChangedButton == MouseButton.Middle && _minerals?.RemoveTag(index, code) == true) {
                    e.Handled = true;
                    DrawCanvas();
                }
            };

            strip.Children.Add(chip);
        }

        var add = new System.Windows.Controls.Border {
            Background = System.Windows.Media.Brushes.Gainsboro,
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(6, 1, 6, 1),
            Margin = new Thickness(2),
            Cursor = System.Windows.Input.Cursors.Hand,
            Child = new System.Windows.Controls.TextBlock {
                Text = AppConsts.AddTagSymbol,
                VerticalAlignment = VerticalAlignment.Center
            }
        };
        add.MouseLeftButtonUp += (_, _) => AddTagClick(index);
        strip.Children.Add(add);
    }

    private TagPickerWindow? CreateTagPicker(int index)
    {
        if (_minerals is not { } minerals || minerals.GetPanel(index) is not { } panel) {
            return null;
        }

        var present = TagRegex().Matches(panel.Img.Tags).Select(match => match.Value).ToHashSet();
        var tags = minerals.GetTagsByPopularity().Where(tag => !present.Contains(tag.Code));
        return new TagPickerWindow(tags, code => _tagInfo.TryGetValue(code, out var info) ? info.Thumbnail : null);
    }

    private NewTagWindow? CreateNewTagDialog(int index) =>
        _minerals is { } minerals && minerals.CreatePanelThumbnail(index) is { } thumbnail
            ? new NewTagWindow(thumbnail, DecodeThumbnail(thumbnail)!, minerals.HasTag)
            : null;

    private void NewTagClick(int index)
    {
        if (CreateNewTagDialog(index) is not { } dialog) {
            return;
        }

        dialog.Owner = this;
        dialog.ShowDialog();
        ApplyNewTag(index, dialog);
    }

    private void ApplyNewTag(int index, NewTagWindow dialog)
    {
        if (!dialog.Accepted || _minerals is not { } minerals ||
            !minerals.CreateTag(dialog.Code, dialog.Description, dialog.Thumbnail)) {
            return;
        }

        _tagInfo[dialog.Code] = (dialog.Description, DecodeThumbnail(dialog.Thumbnail));
        minerals.AddTag(index, dialog.Code);
        DrawCanvas();
    }

    private async void AddTagClick(int index)
    {
        if (CreateTagPicker(index) is not { } picker) {
            return;
        }

        picker.Owner = this;
        picker.ShowDialog();

        if (picker.NewTagRequested) {
            NewTagClick(index);
            return;
        }

        if (picker.SelectedCode is not { } code || _minerals is not { } minerals || !minerals.AddTag(index, code)) {
            return;
        }

        // the first image with this code makes its thumbnail possible
        if (!_tagInfo.TryGetValue(code, out var known) || known.Thumbnail is null) {
            await Task.Run(() =>
            {
                foreach (var (tag, info) in minerals.GetTagInfo([code], _progress)) {
                    _tagInfo[tag] = (info.Description, DecodeThumbnail(info.Thumbnail));
                }
            }).ConfigureAwait(true);
        }

        DrawCanvas();
    }

    private static System.Windows.Media.Color TagColor(string code)
    {
        var hue = code.Aggregate(17, (hash, c) => unchecked(hash * 31 + c)) % 360;
        hue = (hue + 360) % 360;
        const double saturation = 0.55;
        const double lightness = 0.82;
        var chroma = (1.0 - Math.Abs(2.0 * lightness - 1.0)) * saturation;
        var x = chroma * (1.0 - Math.Abs(hue / 60.0 % 2.0 - 1.0));
        var m = lightness - chroma / 2.0;
        var (r, g, b) = (hue / 60) switch {
            0 => (chroma, x, 0.0),
            1 => (x, chroma, 0.0),
            2 => (0.0, chroma, x),
            3 => (0.0, x, chroma),
            4 => (x, 0.0, chroma),
            _ => (chroma, 0.0, x)
        };
        return System.Windows.Media.Color.FromRgb(
            (byte)Math.Round((r + m) * 255.0),
            (byte)Math.Round((g + m) * 255.0),
            (byte)Math.Round((b + m) * 255.0));
    }

    [GeneratedRegex("[A-Z][a-z]?")]
    private static partial Regex TagRegex();

    private void RedrawCanvas()
    {
        var minerals = _minerals;
        if (minerals is null) {
            return;
        }

        var ws = new double[2];
        var hs = new double[2];
        for (var index = 0; index < 2; index++) {
            var panel = minerals.GetPanel(index);
            if (!panel.HasValue) {
                return;
            }

            ws[index] = panel!.Value.DisplayWidth;
            hs[index] = panel.Value.DisplayHeight;
        }

        var aW = _picsMaxWidth / (ws[0] + ws[1]);
        var aH = _picsMaxHeight / Math.Max(hs[0], hs[1]);
        var a = Math.Min(aW, aH);
        if (a > 1.0) {
            a = 1.0;
        }

        SizeToContent = SizeToContent.Manual;
        Grid.ColumnDefinitions[0].Width = new GridLength(ws[0] * a, GridUnitType.Pixel);
        Grid.ColumnDefinitions[1].Width = new GridLength(ws[1] * a, GridUnitType.Pixel);
        Grid.RowDefinitions[1].Height = new GridLength(Math.Max(hs[0], hs[1]) * a, GridUnitType.Pixel);
        Grid.Width = (ws[0] + ws[1]) * a;
        Grid.Height = Math.Max(hs[0], hs[1]) * a + _labelMaxHeight + _tagsMaxHeight;
        SizeToContent = SizeToContent.WidthAndHeight;
        Left = SystemParameters.WorkArea.Left + (SystemParameters.WorkArea.Width - AppConsts.WindowMargin - Width) / 2;
        Top = SystemParameters.WorkArea.Top + (SystemParameters.WorkArea.Height - AppConsts.WindowMargin - Height) / 2;
    }

    private async void ImgPanelExport()
    {
        var minerals = _minerals;
        if (minerals is null) {
            return;
        }

        DisableElements();
        try {
            await Task.Run(() => { minerals.Export(_progress); }).ConfigureAwait(true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
            Status.Text = $"export failed: {exception.Message}";
        }

        EnableElements();
    }

    private async void ImgPanelDeleteLeft()
    {
        var minerals = _minerals;
        if (minerals is null) {
            return;
        }

        DisableElements();
        await Task.Run(() => { minerals.DeleteLeft(_progress); }).ConfigureAwait(true);
        await FindAsync(minerals, null);
        DrawCanvas();
        EnableElements();
    }

    private async void ImgPanelDeleteRight()
    {
        var minerals = _minerals;
        if (minerals is null) {
            return;
        }

        DisableElements();
        await Task.Run(() => { minerals.DeleteRight(_progress); }).ConfigureAwait(true);
        await FindAsync(minerals, null);
        DrawCanvas();
        EnableElements();
    }

    private async void RotateClick(RotateMode rotatemode)
    {
        var minerals = _minerals;
        if (minerals?.GetPanel(0) is not { } left) {
            return;
        }

        DisableElements();
        await Task.Run(() => { minerals.Rotate(left.Hash, rotatemode, left.Img.FlipMode); }).ConfigureAwait(true);
        await FindAsync(minerals, left.Hash);
        DrawCanvas();
        EnableElements();
    }

    private async void FlipClick(FlipMode flipmode)
    {
        var minerals = _minerals;
        if (minerals?.GetPanel(0) is not { } left) {
            return;
        }

        DisableElements();
        await Task.Run(() => { minerals.Rotate(left.Hash, left.Img.RotateMode, flipmode); }).ConfigureAwait(true);
        await FindAsync(minerals, left.Hash);
        DrawCanvas();
        EnableElements();
    }

    private static void CloseApp()
    {
        System.Windows.Application.Current.Shutdown();
    }

    private void RefreshClick()
    {
        DisableElements();
        DrawCanvas();
        EnableElements();
    }

    private void ToggleXorClick()
    {
        var minerals = _minerals;
        if (minerals is null) {
            return;
        }

        DisableElements();
        minerals.ShowXOR = !minerals.ShowXOR;
        minerals.UpdateRightPanel();
        DrawCanvas();
        EnableElements();
    }

    private void OnKeyDown(Key key)
    {
        switch (key) {
            case Key.V:
                ToggleXorClick();
                break;
        }
    }
}
