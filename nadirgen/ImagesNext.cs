/*
using Microsoft.Data.Sqlite;
using System.Diagnostics;

namespace ImgMzx;

public partial class Images : IDisposable
{
    /// <summary>
    /// For every image (or the first `limit` by slot) finds its next partner: the neighbour at
    /// position counter mod min(PartnerRotation, n - 1) by vector distance, ties by slot (as in
    /// FindPartner), and writes nexthash, nextdistance and nextcounter to the database.
    /// Images are processed in blocks: every library vector is read once per block and compared
    /// with all images of the block while it is in cache.
    /// </summary>
    public void ComputeAllNext(IProgress<string>? progress, int limit = int.MaxValue)
    {
        lock (_lock) {
            var slots = _hashToIndex.Values.ToArray();
            Array.Sort(slots);
            var n = slots.Length;
            if (n < 2) {
                return;
            }

            const int blockSize = 16;
            var count = Math.Min(limit, n);
            var nextSlot = new int[count];
            var nextDistance = new float[count];
            var blocks = (count + blockSize - 1) / blockSize;
            var done = 0;
            var lastReport = 0L;
            var sw = Stopwatch.StartNew();

            Parallel.For(0, blocks, block => {
                var from = block * blockSize;
                var size = Math.Min(blockSize, count - from);
                var queries = new float[size][];
                var heaps = new PriorityQueue<int, (float Distance, int Slot)>[size];
                var keep = new int[size];
                for (var q = 0; q < size; q++) {
                    var slot = slots[from + q];
                    queries[q] = _vectors.AsSpan(slot * AppConsts.VectorSize, AppConsts.VectorSize).ToArray();
                    // Keeps the position+1 smallest; the root is the largest of them.
                    keep[q] = _counter[slot] % Math.Min(AppConsts.PartnerRotation, n - 1) + 1;
                    heaps[q] = new PriorityQueue<int, (float Distance, int Slot)>(
                        keep[q] + 1,
                        Comparer<(float Distance, int Slot)>.Create((a, b) => b.CompareTo(a)));
                }

                for (var j = 0; j < n; j++) {
                    var candidate = slots[j];
                    var vector = _vectors.AsSpan(candidate * AppConsts.VectorSize, AppConsts.VectorSize);
                    for (var q = 0; q < size; q++) {
                        if (candidate == slots[from + q]) {
                            continue;
                        }

                        var key = (Vit.ComputeDistance(queries[q], vector), candidate);
                        var heap = heaps[q];
                        if (heap.Count < keep[q]) {
                            heap.Enqueue(candidate, key);
                        }
                        else {
                            heap.TryPeek(out _, out var worst);
                            if (key.CompareTo(worst) < 0) {
                                heap.EnqueueDequeue(candidate, key);
                            }
                        }
                    }
                }

                for (var q = 0; q < size; q++) {
                    heaps[q].TryPeek(out var slot, out var key);
                    nextSlot[from + q] = slot;
                    nextDistance[from + q] = key.Distance;
                }

                var total = Interlocked.Add(ref done, size);
                var elapsed = sw.ElapsedMilliseconds;
                var previous = Interlocked.Read(ref lastReport);
                if (elapsed - previous >= 1000 && Interlocked.CompareExchange(ref lastReport, elapsed, previous) == previous) {
                    var eta = TimeSpan.FromMilliseconds(elapsed * (double)(count - total) / total);
                    progress?.Report($"{total}/{count} ({100.0 * total / count:F1}%) elapsed {sw.Elapsed:hh\\:mm\\:ss} ETA {eta:hh\\:mm\\:ss}");
                }
            });

            progress?.Report($"computed {count} in {sw.Elapsed:hh\\:mm\\:ss}, writing{AppConsts.CharEllipsis}");

            using var transaction = _sqlConnection.BeginTransaction();
            using var command = new SqliteCommand(
                $@"UPDATE {AppConsts.TableImages} SET
                    {AppConsts.AttributeNextHash} = @nexthash,
                    {AppConsts.AttributeNextDistance} = @nextdistance,
                    {AppConsts.AttributeNextCounter} = @nextcounter
                   WHERE {AppConsts.AttributeHash} = @hash",
                _sqlConnection,
                transaction);
            var pNextHash = command.Parameters.Add("@nexthash", SqliteType.Text);
            var pNextDistance = command.Parameters.Add("@nextdistance", SqliteType.Real);
            var pNextCounter = command.Parameters.Add("@nextcounter", SqliteType.Integer);
            var pHash = command.Parameters.Add("@hash", SqliteType.Text);
            for (var i = 0; i < count; i++) {
                var slot = slots[i];
                _nextHash[slot] = _slotToHash[nextSlot[i]];
                _nextDistance[slot] = nextDistance[i];
                _nextCounter[slot] = _counter[nextSlot[i]];
                pNextHash.Value = _nextHash[slot];
                pNextDistance.Value = _nextDistance[slot];
                pNextCounter.Value = _nextCounter[slot];
                pHash.Value = _slotToHash[slot];
                command.ExecuteNonQuery();
            }

            transaction.Commit();
            progress?.Report($"done: {count} images in {sw.Elapsed:hh\\:mm\\:ss}");
        }
    }

    /// <summary>
    /// Finds the next partner of one image with FindPartner (position counter mod rotation)
    /// and stores nexthash, nextdistance and nextcounter.
    /// </summary>
    public void RecomputeNext(string hash)
    {
        lock (_lock) {
            if (!_hashToIndex.TryGetValue(hash, out var slot)) {
                return;
            }

            var vector = _vectors.AsSpan(slot * AppConsts.VectorSize, AppConsts.VectorSize);
            var (next, distance, _) = FindPartner(vector, hash);
            var nextCounter = _hashToIndex.TryGetValue(next, out var nextSlot) ? _counter[nextSlot] : 0;
            UpdateImgInDatabaseUnlocked(hash, AppConsts.AttributeNextHash, next);
            UpdateImgInDatabaseUnlocked(hash, AppConsts.AttributeNextDistance, (double)distance);
            UpdateImgInDatabaseUnlocked(hash, AppConsts.AttributeNextCounter, nextCounter);
        }
    }

    /// <summary>
    /// After an import: every old image to which the new one is closer than its current next
    /// partner gets a new one, because its order of neighbours shifted by one. Returns how
    /// many were recomputed (about 2 on average, rarely more than 10).
    /// </summary>
    public int RecomputeNextOfShifted(string hash)
    {
        lock (_lock) {
            if (!_hashToIndex.TryGetValue(hash, out var slotNew)) {
                return 0;
            }

            var query = _vectors.AsSpan(slotNew * AppConsts.VectorSize, AppConsts.VectorSize).ToArray();
            var slots = _hashToIndex.Values.Where(slot => slot != slotNew).ToArray();
            var shifted = new bool[slots.Length];
            Parallel.For(0, slots.Length, i => {
                var vector = _vectors.AsSpan(slots[i] * AppConsts.VectorSize, AppConsts.VectorSize);
                shifted[i] = Vit.ComputeDistance(query, vector) < _nextDistance[slots[i]];
            });

            var count = 0;
            for (var i = 0; i < slots.Length; i++) {
                if (shifted[i]) {
                    RecomputeNext(_slotToHash[slots[i]]);
                    count++;
                }
            }

            return count;
        }
    }

    /// <summary>
    /// Everyone whose next partner is `hash` gets a new one (after a deletion or a new vector).
    /// </summary>
    private void RecomputeNextOfPointersTo(string hash)
    {
        lock (_lock) {
            foreach (var pointer in GetPointersTo(hash)) {
                RecomputeNext(pointer);
            }
        }
    }

    /// <summary>
    /// Everyone whose next partner is `hash` gets its new counter as nextcounter.
    /// </summary>
    private void UpdateNextCounterOfPointersTo(string hash, int counter)
    {
        lock (_lock) {
            foreach (var pointer in GetPointersTo(hash)) {
                UpdateImgInDatabaseUnlocked(pointer, AppConsts.AttributeNextCounter, counter);
            }
        }
    }

    private List<string> GetPointersTo(string hash)
    {
        var pointers = new List<string>();
        foreach (var slot in _hashToIndex.Values) {
            if (string.Equals(_nextHash[slot], hash, StringComparison.Ordinal)) {
                pointers.Add(_slotToHash[slot]);
            }
        }

        return pointers;
    }
}
*/