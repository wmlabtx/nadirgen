namespace nadirgen;

public readonly record struct Img(
    string Hash,
    DateTime LastView,
    RotateMode RotateMode,
    FlipMode FlipMode,
    int Counter,
    string Tags,
    string Recycled);
