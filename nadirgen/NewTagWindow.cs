using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace nadirgen;

public sealed class NewTagWindow : Window
{
    private const int ViewSize = Minerals.TagThumbnailSize * 2;

    public static Brush ErrorBrush { get; } = Brushes.LightCoral;

    private readonly Func<string, bool> _exists;

    public TextBox CodeBox { get; } = new() { MaxLength = 2, Width = 48, FontSize = 16, FontWeight = FontWeights.Bold, TextAlignment = TextAlignment.Center };

    public TextBox DescriptionBox { get; } = new() { FontSize = 14, Margin = new Thickness(0, 4, 0, 4) };

    public Button OkButton { get; } = new() { Content = "OK", IsDefault = true, IsEnabled = false, Width = 72, HorizontalAlignment = HorizontalAlignment.Right };

    public byte[] Thumbnail { get; }

    public bool Accepted { get; private set; }

    public string Code => CodeBox.Text;

    public string Description => DescriptionBox.Text.Trim();

    public NewTagWindow(byte[] thumbnail, BitmapSource background, Func<string, bool> exists)
    {
        Thumbnail = thumbnail;
        _exists = exists;
        Title = "New tag";
        SizeToContent = SizeToContent.WidthAndHeight;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var fields = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(8) };
        fields.Children.Add(Label("code"));
        fields.Children.Add(CodeBox);
        fields.Children.Add(Label("description"));
        fields.Children.Add(DescriptionBox);
        fields.Children.Add(OkButton);

        var root = new Grid { Width = ViewSize, Height = ViewSize };
        root.Children.Add(new Image { Source = background, Stretch = Stretch.Fill });
        root.Children.Add(fields);
        Content = root;

        CodeBox.TextChanged += (_, _) => Validate();
        OkButton.Click += (_, _) =>
        {
            Accepted = true;
            Close();
        };
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) {
                Close();
            }
        };
        Loaded += (_, _) => CodeBox.Focus();
    }

    private static OutlinedText Label(string text) => new() { Text = text, HorizontalAlignment = HorizontalAlignment.Center };

    private void Validate()
    {
        var text = CodeBox.Text;
        if (text.Length > 0) {
            var normalized = char.ToUpperInvariant(text[0]) + text[1..].ToLowerInvariant();
            if (normalized != text) {
                var caret = CodeBox.CaretIndex;
                CodeBox.Text = normalized;
                CodeBox.CaretIndex = caret;
                return;
            }
        }

        var valid = Minerals.IsValidTagCode(text) && !_exists(text);
        OkButton.IsEnabled = valid;
        if (valid || text.Length == 0) {
            CodeBox.ClearValue(Control.BackgroundProperty);
        }
        else {
            CodeBox.Background = ErrorBrush;
        }
    }
}
