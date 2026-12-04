using NidusVision.Core.Inference;
using NidusVision.Inference;

namespace NidusVision.Web.Inference;

public sealed class PersonDetectorSelection(ILogger<HumanDetector> logger, string contentRoot)
    : IHumanDetector, IDisposable
{
    private readonly Lock _gate = new();
    private string? _applied;
    private HumanDetector? _detector;

    public bool HasOverride => PersonModelPath.CustomPath is not null;

    public bool IsAvailable
    {
        get
        {
            lock (_gate)
            {
                return _detector?.IsAvailable == true;
            }
        }
    }

    // Only the ingest supervisor applies settings. The detection worker keeps using
    // the old session while the new one loads, and the swap waits for any in-flight frame.
    public void Apply(string selection)
    {
        var key = EffectiveKey(selection);
        lock (_gate)
        {
            if (_applied == key)
            {
                return;
            }
        }

        var next = new HumanDetector(logger, contentRoot, selection);
        lock (_gate)
        {
            _detector?.Dispose();
            _detector = next;
            _applied = key;
        }
    }

    public (bool Loading, string? Error) GetStatus(string selection)
    {
        lock (_gate)
        {
            return _applied == EffectiveKey(selection) ? (false, _detector?.LoadError) : (true, null);
        }
    }

    public IReadOnlyList<BoundingBox> Detect(
        ReadOnlySpan<byte> rgb24, int width, int height, int sourceWidth, int sourceHeight, float threshold)
    {
        lock (_gate)
        {
            return _detector?.Detect(rgb24, width, height, sourceWidth, sourceHeight, threshold) ?? [];
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _detector?.Dispose();
            _detector = null;
        }
    }

    private string EffectiveKey(string selection) => HasOverride ? "custom" : selection;
}
