using nadirgen.palette;
using System.IO;

namespace nadirgen;

public sealed partial class Minerals : IDisposable
{
    public Panel? GetPanel(int id) => id is 0 or 1 ? _imgPanels[id] : null;

    public bool SetLeftPanel(string hash, IProgress<string>? progress = null)
    {
        ClearPanel(0);
        var panel = LoadPanel(hash, progress);
        if (panel == null) {
            return false;
        }

        _imgPanels[0] = panel;
        return true;
    }

    public bool SetRightPanel(string hash, IProgress<string>? progress = null)
    {
        ClearPanel(1);
        if (LoadPanel(hash, progress) is not { } panel) {
            return false;
        }

        if (ShowXOR && _imgPanels[0]?.Picture is { } left) {
            var composite = AppPicture.Composite(left, panel.Picture!);
            panel.Picture!.Dispose();
            panel.Picture = composite;
        }

        _imgPanels[1] = panel;
        return true;
    }

    private Panel? LoadPanel(string hash, IProgress<string>? progress)
    {
        if (!AppHash.IsValidHash(hash) || !ContainsImg(hash)) {
            return null;
        }

        var data = AppFile.ReadData(hash, _minerals_path, _key);
        if (data == null) {
            return null;
        }

        var img = GetImg(hash);
        if (string.IsNullOrEmpty(img.Hash)) {
            return null;
        }

        if (!AppPicture.TryLoad(data, img.RotateMode, img.FlipMode, out var picture)) {
            return null;
        }

        ConvertMex(img, data, progress);

        AppMetadata.GetMetadata(data, out var taken, out var meta);
        return new Panel {
            Hash = hash,
            Img = img,
            Size = data.LongLength,
            Picture = picture,
            Extension = picture.Extension,
            Taken = taken,
            MetaData = meta,
            DisplayWidth = picture.Width,
            DisplayHeight = picture.Height
        };
    }

    // a failure must leave the panel loaded: Find removes an image whose panel cannot be loaded
    private void ConvertMex(Img img, byte[] data, IProgress<string>? progress)
    {
        var mexFile = AppFile.GetFileName(img.Hash, _minerals_path, AppConsts.MexExtension);
        if (!File.Exists(mexFile)) {
            return;
        }

        try {
            progress?.Report($"converting {img.Hash}{AppConsts.CharEllipsis}");
            // the vector is taken from the picture as stored, without rotation and flip
            if (!AppPicture.TryLoad(data, out var picture)) {
                return;
            }

            using (picture) {
                SetVector(img, AppPalette.GetVector(picture));
            }

            // the png may be left by an interrupted conversion
            if (!HasValidPng(img.Hash)) {
                AppFile.WriteData(img.Hash, data, _minerals_path, _key, GetTexture(progress));
                if (!HasValidPng(img.Hash)) {
                    throw new InvalidDataException("written png does not pass the check");
                }
            }

            File.Move(mexFile, AppFile.GetFileName(img.Hash, _minerals_path, AppConsts.ConvertedExtension), overwrite: true);
        }
        catch (Exception exception) {
            progress?.Report($"{img.Hash} is not converted: {exception.Message}");
        }
    }

    private bool HasValidPng(string hash)
    {
        var data = AppFile.ReadFile(AppFile.GetFileName(hash, _minerals_path, AppConsts.PngExtension), _key);
        return data is not null && AppHash.GetHash(data) == hash;
    }

    private void ClearPanel(int index)
    {
        _imgPanels[index]?.Picture?.Dispose();
        _imgPanels[index] = null;
    }

    private void UpdatePanel(int index, Panel panel)
    {
        var img = GetImg(panel.Hash);
        if (img.Hash.Length == AppConsts.HashLength) {
            panel.Img = img;
            _imgPanels[index] = panel;
        }
    }
}
