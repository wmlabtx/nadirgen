using System.Security.Policy;
using System.IO;
using System.Text;

namespace nadirgen;

public sealed partial class Minerals : IDisposable
{
    private const int VectorSlotReserve = 10_000;
    private const int PartnerRotation = 100;

    private float[] _vectors = [];
    private readonly Dictionary<string, int> _hashToIndex = new(StringComparer.Ordinal);
    private string[] _slotToHash = [];
    private Stack<int> _freeSlots = new();

    private float[] ComputeVector(AppPicture picture, IProgress<string>? progress)
    {
        lock (_siglipLock) {
            if (_siglip is null) {
                progress?.Report($"Loading vector model{AppConsts.CharEllipsis}");
                _siglip = new AppSiglip(models_path);
            }

            return _siglip.GetVector(picture);
        }
    }

    private bool HasVector(string hash) => GetVector(hash).ContainsAnyExcept(0f);

    // also completes the records left by an interrupted import
    private void ComputeEmptyVectors(IProgress<string>? progress)
    {
        var hashes = GetAllHashes().Where(hash => !HasVector(hash)).ToArray();
        for (var i = 0; i < hashes.Length; i++) {
            var hash = hashes[i];
            progress?.Report($"calculating vector {i + 1} of {hashes.Length}{AppConsts.CharEllipsis}");
            var data = AppFile.ReadData(hash, _minerals_path, _key);
            if (data is null || !AppPicture.TryLoad(data, out var picture)) {
                progress?.Report($"{hash} cannot be read, its vector is empty");
                continue;
            }

            using (picture) {
                SetVector(GetImg(hash), ComputeVector(picture, progress));
            }
        }
    }

    // 8 GB of video memory do not hold both models: a cover takes 50 seconds instead of 2
    private void UnloadSiglip()
    {
        lock (_siglipLock) {
            _siglip?.Dispose();
            _siglip = null;
        }
    }

    private void AllocateVectors(int capacity)
    {
        _vectors = new float[capacity * AppConsts.VectorSize];
        _slotToHash = new string[capacity];
        Array.Fill(_slotToHash, string.Empty);
        _hashToIndex.Clear();
        _hashToIndex.EnsureCapacity(capacity);
        _freeSlots = new Stack<int>(capacity);
    }

    private void GrowVectors()
    {
        var oldCapacity = _slotToHash.Length;
        var newCapacity = oldCapacity + VectorSlotReserve;
        Array.Resize(ref _vectors, newCapacity * AppConsts.VectorSize);
        Array.Resize(ref _slotToHash, newCapacity);
        Array.Fill(_slotToHash, string.Empty, oldCapacity, VectorSlotReserve);
        for (var slot = newCapacity - 1; slot >= oldCapacity; slot--) {
            _freeSlots.Push(slot);
        }
    }

    private int AddVector(string hash, ReadOnlySpan<float> vector)
    {
        if (vector.Length != AppConsts.VectorSize) {
            throw new ArgumentException($"Vector length must be {AppConsts.VectorSize}", nameof(vector));
        }

        lock (_lock) {
            if (_hashToIndex.TryGetValue(hash, out var existingSlot)) {
                vector.CopyTo(_vectors.AsSpan(existingSlot * AppConsts.VectorSize, AppConsts.VectorSize));
                return existingSlot;
            }

            if (_freeSlots.Count == 0) {
                GrowVectors();
            }

            var slot = _freeSlots.Pop();
            vector.CopyTo(_vectors.AsSpan(slot * AppConsts.VectorSize, AppConsts.VectorSize));
            _hashToIndex[hash] = slot;
            _slotToHash[slot] = hash;
            return slot;
        }
    }

    private void RemoveVector(string hash)
    {
        lock (_lock) {
            if (_hashToIndex.Remove(hash, out var slot)) {
                _slotToHash[slot] = string.Empty;
                _freeSlots.Push(slot);
            }
        }
    }

    private void UpdateVector(string hash, ReadOnlySpan<float> vector)
    {
        if (vector.Length != AppConsts.VectorSize) {
            throw new ArgumentException($"Vector length must be {AppConsts.VectorSize}", nameof(vector));
        }

        lock (_lock) {
            if (_hashToIndex.TryGetValue(hash, out var slot)) {
                vector.CopyTo(_vectors.AsSpan(slot * AppConsts.VectorSize, AppConsts.VectorSize));
            }
        }
    }

    public ReadOnlySpan<float> GetVector(string hash)
    {
        lock (_lock) {
            if (_hashToIndex.TryGetValue(hash, out var slot)) {
                return _vectors.AsSpan(slot * AppConsts.VectorSize, AppConsts.VectorSize);
            }

            return [];
        }
    }

    public string GetY(string hashX)
    {
        var counter = GetImg(hashX).Counter;
        lock (_lock) {
            if (!_hashToIndex.TryGetValue(hashX, out var slotX)) {
                return string.Empty;
            }

            // an image marked for deletion may be shown on the left only
            var recycled = GetRecycledHashes();
            var candidates = _hashToIndex
                .Where(pair => pair.Value != slotX && !_unreadable.Contains(pair.Key) && !recycled.Contains(pair.Key))
                .ToArray();
            if (candidates.Length == 0) {
                return string.Empty;
            }

            var query = _vectors.AsSpan(slotX * AppConsts.VectorSize, AppConsts.VectorSize).ToArray();
            var distances = new float[candidates.Length];
            Parallel.For(0, candidates.Length, i => {
                distances[i] = AppSiglip.Distance(query, _vectors.AsSpan(candidates[i].Value * AppConsts.VectorSize, AppConsts.VectorSize));
            });

            var position = counter % Math.Min(PartnerRotation, candidates.Length);
            return Enumerable.Range(0, candidates.Length)
                .OrderBy(i => distances[i])
                .ThenBy(i => candidates[i].Key, StringComparer.Ordinal)
                .Select(i => candidates[i].Key)
                .ElementAt(position);
        }
    }

    // the partner which is gone takes the mark with it, so the last copy is never removed
    private void DropLostMark(string hash)
    {
        var recycled = GetImg(hash).Recycled;
        if (recycled.Length > 0 && !ContainsImg(recycled)) {
            ConfirmImg(hash);
        }
    }

    // a marked image is shown with the partner it was marked with, even if that one is marked too
    private string GetPartner(Img img)
    {
        lock (_lock) {
            return img.Recycled.Length > 0 && !_unreadable.Contains(img.Recycled) ? img.Recycled : GetY(img.Hash);
        }
    }

    // a damaged image is saved to the bad folder and only then removed, anything else is just skipped
    private void SetAside(string hash, IProgress<string>? progress)
    {
        lock (_lock) {
            _unreadable.Add(hash);
        }

        try {
            var data = AppFile.ReadData(hash, _minerals_path, _key);
            if (data is null) {
                progress?.Report($"{hash} cannot be read, skipped");
                return;
            }

            if (AppPicture.TryLoad(data, out var picture)) {
                picture.Dispose();
                progress?.Report($"{hash} is not loaded, skipped");
                return;
            }

            var file = AppFile.GetRecycledName(hash, BadExtension, _bad_path, DateTime.Now);
            SaveVerified(hash, data, file);
            RemoveImg(hash);
            progress?.Report($"{hash} is damaged, moved to {file}");
        }
        catch (Exception exception) {
            progress?.Report($"{hash} is skipped: {exception.Message}");
        }
    }

    public void Find(string? hashX, IProgress<string>? progress)
    {
        var failures = 0;
        do {
            // a lost disk must not send the search through the whole database
            if (failures >= MaxFailuresInRow) {
                progress?.Report($"{failures} images in a row cannot be loaded, check {_minerals_path}");
                return;
            }

            if (string.IsNullOrEmpty(hashX)) {
                hashX = GetX();
                if (string.IsNullOrEmpty(hashX)) {
                    var totalcount = GetCount();
                    progress?.Report($"totalcount = {totalcount}");
                    return;
                }
            }

            DropLostMark(hashX);
            if (!SetLeftPanel(hashX, progress)) {
                SetAside(hashX, progress);
                failures++;
                hashX = null;
                continue;
            }

            var imgX = GetImg(hashX);
            if (!HasVector(hashX)) {
                progress?.Report($"calculating vector{AppConsts.CharEllipsis}");
                var imagedata = AppFile.ReadData(hashX, _minerals_path, _key);
                if (imagedata == null || !AppPicture.TryLoad(imagedata, out var picture)) {
                    hashX = null;
                    continue;
                }

                using (picture) {
                    SetVector(imgX, ComputeVector(picture, progress));
                }
            }

            var hashY = GetPartner(imgX);
            if (hashY.Length == 0) {
                progress?.Report($"no partner for {hashX}");
                return;
            }

            if (!SetRightPanel(hashY, progress)) {
                SetAside(hashY, progress);
                failures++;
                continue;
            }

            var sb = new StringBuilder();
            var totalimages = GetCount();
            var diff = totalimages - _maxImages;
            var (unviewed, viewedOnce) = CountUnviewed();
            sb.Append($"{unviewed}/{viewedOnce}/{totalimages} ({diff}) ");
            var lastview = Helper.TimeIntervalToString(DateTime.Now.Subtract(imgX.LastView));
            sb.Append($"[{lastview} ago] ");
            progress?.Report(sb.ToString());
            TakeTurn(hashX, hashY);
            break;
        }
        while (true);
    }

    public bool UpdateRightPanel()
    {
        return SetRightPanel(_imgPanels[1]!.Value.Hash);
    }

    // the clicked image is confirmed, but both have been seen
    public void Confirm(int id, DateTime now)
    {
        if (GetPanel(0) is not { } left || GetPanel(id) is not { } confirmed) {
            return;
        }

        MarkShown(left.Img, now);
        TouchPanels(now);
        ConfirmImg(confirmed.Hash);
    }

    private void TouchPanels(DateTime now)
    {
        foreach (var panel in _imgPanels) {
            if (panel is { } shown) {
                UpdateImgInDatabase(shown.Hash, null, (AttributeLastView, now.Ticks));
            }
        }
    }

    public void DeleteLeft(IProgress<string>? progress)
    {
        progress?.Report($"Deleting{AppConsts.CharEllipsis}");
        var hashX = _imgPanels[0]!.Value.Hash;
        var now = DateTime.Now;
        // marking the left image is a view of it too
        MarkShown(GetImg(hashX), now);
        TouchPanels(now);
        DeleteImg(hashX, _imgPanels[1]!.Value.Hash);
    }

    public void DeleteRight(IProgress<string>? progress)
    {
        progress?.Report($"Deleting{AppConsts.CharEllipsis}");
        var hashX = _imgPanels[0]!.Value.Hash;
        var hashY = _imgPanels[1]!.Value.Hash;
        var now = DateTime.Now;
        // the counter of the left image moves on, otherwise the same pair would come again
        MarkShown(GetImg(hashX), now);
        TouchPanels(now);
        DeleteImg(hashY, hashX);
    }

    public void Export(IProgress<string>? progress)
    {
        progress?.Report($"Exporting{AppConsts.CharEllipsis}");
        var filename0 = Export(_imgPanels[0]!.Value.Hash);
        var filename1 = Export(_imgPanels[1]!.Value.Hash);
        progress?.Report($"Exported {filename0} and {filename1} to {_export_path}");
    }

    public void Rotate(string hash, RotateMode rotatemode, FlipMode flipmode) =>
        SetOrientation(GetImg(hash), rotatemode, flipmode);
}
