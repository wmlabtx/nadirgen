using System.IO;
using nadirgen.palette;

namespace nadirgen;

public sealed partial class Minerals : IDisposable
{
    private const int MaxImportFiles = 1000;

    // the import folder may be the root of a drive with system folders which cannot be read
    private static EnumerationOptions ImportSearch(bool recurse) =>
        new() { RecurseSubdirectories = recurse, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.System };

    private AppTexture GetTexture(IProgress<string>? progress)
    {
        lock (_textureLock) {
            if (_texture is null) {
                progress?.Report($"Loading texture model{AppConsts.CharEllipsis}");
                _texture = new AppTexture(models_path);
            }

            return _texture;
        }
    }

    private bool ImportFile(string orgfilename, ref int added, ref int found, ref int bad, IProgress<string>? progress)
    {
        var orgname = Path.GetFileNameWithoutExtension(orgfilename);
        var hashByName = orgname.ToLowerInvariant();
        if (AppHash.IsValidHash(hashByName) && ContainsImg(hashByName)) {
            var imagedata = AppFile.ReadData(hashByName, _minerals_path, _key);
            if (imagedata == null) {
                var orgimagedata = AppFile.ReadFile(orgfilename);
                if (orgimagedata == null) {
                    bad++;
                }
                else {
                    AppFile.WriteData(hashByName, orgimagedata, _minerals_path, _key, GetTexture(progress));
                    File.Delete(orgfilename);
                    found++;
                }
            }
            else {
                File.Delete(orgfilename);
                found++;
            }
        }
        else {
            var orgimagedata = AppFile.ReadFile(orgfilename);
            if (orgimagedata == null) {
                bad++;
            }
            else {
                var hash = AppHash.GetHash(orgimagedata);
                if (ContainsImg(hash)) {
                    File.Delete(orgfilename);
                    found++;
                }
                else {
                    using var image = AppPicture.TryLoad(orgimagedata, out var loaded) ? loaded : null;

                    if (image == null) {
                        bad++;
                    }
                    else {
                        var vector = AppPalette.GetVector(image);
                        if (vector == null) {
                            bad++;
                        }
                        else {
                            var lastview = GetRecommendedLastView();
                            var imgnew = new Img(
                                Hash: hash,
                                LastView: lastview,
                                RotateMode: RotateMode.None,
                                FlipMode: FlipMode.None,
                                Counter: 0,
                                Tags: string.Empty,
                                Recycled: 0);

                            AddImg(imgnew, vector.AsSpan());
                            var texture = GetTexture(progress);
                            progress?.Report($"generating cover for {Path.GetFileName(orgfilename)}{AppConsts.CharEllipsis}");
                            AppFile.WriteData(hash, orgimagedata, _minerals_path, _key, texture);
                            File.Delete(orgfilename);
                            added++;
                        }
                    }
                }
            }
        }

        progress?.Report($"importing {orgfilename} (a:{added})/f:{found}/b:{bad}){AppConsts.CharEllipsis}");
        return true;
    }

    public void Import(IProgress<string>? progress)
    {
        var added = 0;
        var found = 0;
        var bad = 0;
        var missed = 0;
        CreateFolders(progress);
        if (!Directory.Exists(_import_path)) {
            return;
        }

        progress?.Report($"scanning {_import_path}{AppConsts.CharEllipsis}");
        var files = Directory.GetFiles(_import_path, "*", ImportSearch(recurse: true));
        Random.Shared.Shuffle(files);
        foreach (var orgfilename in files) {
            if (AppFile.IsRecycledName(orgfilename)) {
                missed++;
                continue;
            }

            if (!ImportFile(orgfilename, ref added, ref found, ref bad, progress)) {
                break;
            }

            if (added >= MaxImportFiles) {
                break;
            }
        }

        progress?.Report($"clean-up {_import_path}{AppConsts.CharEllipsis}");
        CleanupDirectories(_import_path, progress);
        progress?.Report($"Imported a:{added}/f:{found}/b:{bad}/m:{missed}");
    }

    public static void CleanupDirectories(string startLocation, IProgress<string>? progress)
    {
        foreach (var directory in Directory.GetDirectories(startLocation, "*", ImportSearch(recurse: false))) {
            CleanupDirectories(directory, progress);
            if (Directory.GetFiles(directory).Length != 0 || Directory.GetDirectories(directory).Length != 0) {
                continue;
            }

            progress?.Report($"{directory} deleting{AppConsts.CharEllipsis}");
            try {
                Directory.Delete(directory, false);
            }
            catch (IOException) {
            }
        }
    }
}
