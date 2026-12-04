using NidusVision.Core.Inference;

namespace NidusVision.Inference;

internal static class PersonBoxDecoder
{
    public static IReadOnlyList<BoundingBox> DecodeYolo26(ReadOnlySpan<float> rows, float threshold, LetterboxTransform transform)
    {
        var boxes = new List<BoundingBox>();
        for (var i = 0; i < rows.Length; i += 6)
        {
            var score = rows[i + 4];
            if (rows[i + 5] == 0 && score >= threshold)
            {
                AddClipped(
                    boxes,
                    (rows[i] - transform.PadX) / transform.Gain,
                    (rows[i + 1] - transform.PadY) / transform.Gain,
                    (rows[i + 2] - transform.PadX) / transform.Gain,
                    (rows[i + 3] - transform.PadY) / transform.Gain,
                    score, transform.OriginalWidth, transform.OriginalHeight);
            }
        }

        return boxes;
    }

    public static IReadOnlyList<BoundingBox> DecodePicoDet(ReadOnlySpan<float> rows, float threshold, int width, int height)
    {
        var boxes = new List<BoundingBox>();
        for (var i = 0; i < rows.Length; i += 6)
        {
            var score = rows[i + 1];
            if (rows[i] == 0 && score >= threshold)
            {
                AddClipped(boxes, rows[i + 2], rows[i + 3], rows[i + 4], rows[i + 5], score, width, height);
            }
        }

        return boxes;
    }

    private static void AddClipped(
        List<BoundingBox> boxes, float x1, float y1, float x2, float y2, float score, int width, int height)
    {
        var x = Math.Clamp(x1, 0, width);
        var y = Math.Clamp(y1, 0, height);
        var boxWidth = Math.Clamp(x2, 0, width) - x;
        var boxHeight = Math.Clamp(y2, 0, height) - y;
        if (boxWidth >= 1 && boxHeight >= 1 && float.IsFinite(score))
        {
            boxes.Add(new BoundingBox(x, y, boxWidth, boxHeight, score));
        }
    }
}
