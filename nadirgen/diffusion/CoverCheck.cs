namespace nadirgen.diffusion;

// finds the generated pictures which are not a flat top view filling the frame
public static class CoverCheck
{
    private const int Attempts = 5;
    private const int TilesX = 16, TilesY = 8;
    // a tile is blurred when its detail is below this part of the detail of the sharp tiles
    private const float BlurredDetail = 0.2f;
    private const float MaxBlurredShare = 0.08f;
    // a row or a column is flat when its colors deviate less than this
    private const float FlatDeviation = 8;
    private const int MaxFlatLines = 5;
    // a plain white or black backdrop of any shape is searched for in square blocks
    private const int Block = 16;
    private const float MaxBackdropShare = 0.015f;

    // makes a new item until one is accepted, the last attempt is taken as it is
    public static T FirstAccepted<T>(Func<T> make, Func<T, bool> isAccepted)
    {
        for (int attempt = 1; ; attempt++) {
            var item = make();
            if (attempt >= Attempts || isAccepted(item)) return item;
        }
    }

    public static bool IsAccepted(ReadOnlySpan<byte> rgb, int width, int height) =>
        BorderLines(rgb, width, height) <= MaxFlatLines && BackdropShare(rgb, width, height) <= MaxBackdropShare
        && BlurredShare(rgb, width, height) <= MaxBlurredShare;

    // the share of the white or black plain blocks which are connected to an edge, the larger of the two
    public static float BackdropShare(ReadOnlySpan<byte> rgb, int width, int height)
    {
        int columns = width / Block, rows = height / Block;
        bool[] white = new bool[columns * rows], black = new bool[columns * rows];
        for (int row = 0; row < rows; row++) {
            for (int column = 0; column < columns; column++) {
                double sum = 0, squares = 0;
                for (int y = row * Block; y < (row + 1) * Block; y++) {
                    for (int x = column * Block; x < (column + 1) * Block; x++) {
                        int i = 3 * (y * width + x);
                        float gray = 0.299f * rgb[i] + 0.587f * rgb[i + 1] + 0.114f * rgb[i + 2];
                        sum += gray;
                        squares += gray * gray;
                    }
                }

                var mean = sum / (Block * Block);
                var deviation = Math.Sqrt(Math.Max(0, squares / (Block * Block) - mean * mean));
                white[row * columns + column] = mean > 225 && deviation < 3;
                black[row * columns + column] = mean < 10 && deviation < 2;
            }
        }

        return Math.Max(ConnectedToEdge(white, columns), ConnectedToEdge(black, columns)) / (float)white.Length;
    }

    private static int ConnectedToEdge(bool[] plain, int columns)
    {
        int rows = plain.Length / columns, count = 0;
        var queue = new Stack<(int Row, int Column)>();
        for (int row = 0; row < rows; row++) {
            for (int column = 0; column < columns; column++) {
                if (row == 0 || column == 0 || row == rows - 1 || column == columns - 1) queue.Push((row, column));
            }
        }

        while (queue.TryPop(out var cell)) {
            var (row, column) = cell;
            if (row < 0 || row >= rows || column < 0 || column >= columns || !plain[row * columns + column]) continue;

            plain[row * columns + column] = false; // counted once
            count++;
            queue.Push((row - 1, column));
            queue.Push((row + 1, column));
            queue.Push((row, column - 1));
            queue.Push((row, column + 1));
        }

        return count;
    }

    // the widest strip of flat lines along an edge: a frame, a bar or a plain background
    public static int BorderLines(ReadOnlySpan<byte> rgb, int width, int height)
    {
        int top = 0, bottom = 0, left = 0, right = 0;
        while (top < height && IsFlat(rgb, top * width, 1, width)) top++;
        while (bottom < height && IsFlat(rgb, (height - 1 - bottom) * width, 1, width)) bottom++;
        while (left < width && IsFlat(rgb, left, width, height)) left++;
        while (right < width && IsFlat(rgb, width - 1 - right, width, height)) right++;
        return Math.Max(Math.Max(top, bottom), Math.Max(left, right));
    }

    // the share of the tiles which are out of focus compared with the sharp ones
    public static float BlurredShare(ReadOnlySpan<byte> rgb, int width, int height)
    {
        var gray = new float[width * height];
        for (int i = 0; i < gray.Length; i++)
            gray[i] = 0.299f * rgb[3 * i] + 0.587f * rgb[3 * i + 1] + 0.114f * rgb[3 * i + 2];

        // the detail of a tile is the deviation of its Laplacian
        int w = width - 2, h = height - 2;
        var detail = new float[TilesX * TilesY];
        for (int ty = 0; ty < TilesY; ty++) {
            for (int tx = 0; tx < TilesX; tx++) {
                double sum = 0, squares = 0;
                int count = 0;
                for (int y = ty * h / TilesY + 1; y <= (ty + 1) * h / TilesY; y++) {
                    for (int x = tx * w / TilesX + 1; x <= (tx + 1) * w / TilesX; x++) {
                        int i = y * width + x;
                        float laplacian = 4 * gray[i] - gray[i - width] - gray[i + width] - gray[i - 1] - gray[i + 1];
                        sum += laplacian;
                        squares += laplacian * laplacian;
                        count++;
                    }
                }

                var mean = sum / count;
                detail[ty * TilesX + tx] = (float)Math.Sqrt(Math.Max(0, squares / count - mean * mean));
            }
        }

        var sorted = (float[])detail.Clone();
        Array.Sort(sorted);
        var limit = sorted[(int)Math.Round((sorted.Length - 1) * 0.9)] * BlurredDetail;
        return detail.Count(d => d < limit) / (float)detail.Length;
    }

    private static bool IsFlat(ReadOnlySpan<byte> rgb, int start, int step, int count)
    {
        float total = 0;
        for (int channel = 0; channel < 3; channel++) {
            double sum = 0, squares = 0;
            for (int i = 0; i < count; i++) {
                int value = rgb[3 * (start + i * step) + channel];
                sum += value;
                squares += value * value;
            }

            var mean = sum / count;
            total += (float)Math.Sqrt(Math.Max(0, squares / count - mean * mean));
        }

        return total / 3 < FlatDeviation;
    }
}
