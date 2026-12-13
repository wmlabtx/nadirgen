using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace nadirgen;

public sealed class TagPickerWindow : Window
{
    private const int Columns = 3;
    private const int VisibleRows = 5;
    private const int TileMargin = 2;
    private const int TileSize = Minerals.TagThumbnailSize + 2;

    public string? SelectedCode { get; private set; }

    public bool NewTagRequested { get; private set; }

    public TagPickerWindow(IEnumerable<TagUsage> tags, Func<string, BitmapSource?> thumbnail)
    {
        Title = "Add tag";
        SizeToContent = SizeToContent.WidthAndHeight;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var tiles = new System.Windows.Controls.Primitives.UniformGrid { Columns = Columns, VerticalAlignment = VerticalAlignment.Top };
        foreach (var tag in tags) {
            var tile = CreateTile(tag.Code, tag.Code, tag.Description, thumbnail(tag.Code));
            tile.ToolTip = $"{tag.Count}";
            tile.Click += (_, _) =>
            {
                SelectedCode = tag.Code;
                Close();
            };
            tiles.Children.Add(tile);
        }

        var add = CreateTile(null, AppConsts.AddTagSymbol, "new tag", null);
        add.Click += (_, _) =>
        {
            NewTagRequested = true;
            Close();
        };
        tiles.Children.Add(add);

        Content = new ScrollViewer {
            VerticalScrollBarVisibility = ScrollBarVisibility.Visible,
            Height = Math.Min(VisibleRows * (TileSize + TileMargin * 2), SystemParameters.WorkArea.Height - 80),
            Content = tiles
        };

        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) {
                Close();
            }
        };
    }

    private static Button CreateTile(string? code, string accent, string text, BitmapSource? thumbnail)
    {
        var content = new Grid {
            Width = Minerals.TagThumbnailSize,
            Height = Minerals.TagThumbnailSize,
            Background = Brushes.White
        };

        if (thumbnail is not null) {
            content.Children.Add(new Image { Source = thumbnail, Stretch = Stretch.Fill });
        }

        content.Children.Add(new OutlinedText {
            Text = $"{accent} {text}".TrimEnd(),
            AccentLength = accent.Length,
            MaxWidth = Minerals.TagThumbnailSize,
            VerticalAlignment = VerticalAlignment.Bottom,
            HorizontalAlignment = HorizontalAlignment.Center
        });

        return new Button {
            Tag = code,
            Content = content,
            Padding = new Thickness(0),
            Margin = new Thickness(TileMargin),
            BorderThickness = new Thickness(1),
            Cursor = Cursors.Hand
        };
    }
}
