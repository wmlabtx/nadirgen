/*
namespace ImgMzx;

public partial class Images : IDisposable
{
    /// <summary>
    /// Both images were looked at and kept. The subject X (left panel) gets counter and
    /// lastview, then its next partner (one step further in the rotation). Since X's counter
    /// grew, every image whose next partner is X gets the new value as nextcounter.
    /// Nothing else changes, Y included (unless Y's next partner is X).
    /// </summary>
    public void Confirm(IProgress<string>? progress)
    {
        var imgX = GetImg(_imgPanels[0]!.Value.Hash);
        if (string.IsNullOrEmpty(imgX.Hash)) {
            return;
        }

        imgX.Counter++;
        imgX.LastView = DateTime.Now;
        RecomputeNext(imgX.Hash);
        UpdateNextCounterOfPointersTo(imgX.Hash, imgX.Counter);
        progress?.Report($"views: {imgX.Counter}");
    }

    /// <summary>
    /// How many images have counter 0 and counter 1, in one pass.
    /// </summary>
    public (int Unviewed, int ViewedOnce) CountUnviewed()
    {
        lock (_lock) {
            var unviewed = 0;
            var viewedOnce = 0;
            foreach (var slot in _hashToIndex.Values) {
                switch (_counter[slot]) {
                    case 0:
                        unviewed++;
                        break;
                    case 1:
                        viewedOnce++;
                        break;
                }
            }

            return (unviewed, viewedOnce);
        }
    }

    /// <summary>
    /// Soft limit on the collection size: K / sqrt(S), S = SUM(ln(1 + counter)).
    /// Unviewed images (counter 0) weigh nothing; each further view adds less weight,
    /// so the limit shrinks slowly as the collection gets reviewed and never reaches 0.
    /// </summary>
    public int GetDynamicMaxImages()
    {
        lock (_lock) {
            var sum = 0.0;
            foreach (var slot in _hashToIndex.Values) {
                sum += Math.Log(1.0 + _counter[slot]);
            }

            if (sum <= 0.0) {
                return int.MaxValue;
            }

            return (int)Math.Min(AppConsts.MaxImagesK / Math.Sqrt(sum), int.MaxValue);
        }
    }
}
*/