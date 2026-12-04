namespace NidusVision.Inference;

internal static class PicoDetInput
{
    public const int Size = 320;

    public static float[] Pack(ReadOnlySpan<byte> rgb, int width, int height, LetterboxTransform transform)
    {
        var padded = width == transform.InputSize && height == transform.InputSize
            && (width != transform.OriginalWidth || height != transform.OriginalHeight);
        var left = padded ? transform.PadX : 0;
        var top = padded ? transform.PadY : 0;
        var cropWidth = padded ? Math.Clamp((int)Math.Round(transform.OriginalWidth * transform.Gain), 1, width - left) : width;
        var cropHeight = padded ? Math.Clamp((int)Math.Round(transform.OriginalHeight * transform.Gain), 1, height - top) : height;
        var plane = Size * Size;
        var input = new float[3 * plane];
        for (var y = 0; y < Size; y++)
        {
            var sy = Math.Clamp((y + 0.5f) * cropHeight / Size - 0.5f, 0, cropHeight - 1);
            var y0 = (int)sy;
            var firstRow = (top + y0) * width;
            var secondRow = (top + Math.Min(y0 + 1, cropHeight - 1)) * width;
            for (var x = 0; x < Size; x++)
            {
                var sx = Math.Clamp((x + 0.5f) * cropWidth / Size - 0.5f, 0, cropWidth - 1);
                var x0 = left + (int)sx;
                var x1 = Math.Min(x0 + 1, left + cropWidth - 1);
                var fx = sx - (int)sx;
                var fy = sy - y0;
                var index = y * Size + x;
                input[index] = (Interpolate(rgb, firstRow, secondRow, x0, x1, fx, fy, 0) / 255f - 0.485f) / 0.229f;
                input[plane + index] = (Interpolate(rgb, firstRow, secondRow, x0, x1, fx, fy, 1) / 255f - 0.456f) / 0.224f;
                input[2 * plane + index] = (Interpolate(rgb, firstRow, secondRow, x0, x1, fx, fy, 2) / 255f - 0.406f) / 0.225f;
            }
        }

        return input;
    }

    private static float Interpolate(
        ReadOnlySpan<byte> rgb, int row0, int row1, int x0, int x1, float fx, float fy, int channel)
    {
        var top = float.Lerp(rgb[(row0 + x0) * 3 + channel], rgb[(row0 + x1) * 3 + channel], fx);
        var bottom = float.Lerp(rgb[(row1 + x0) * 3 + channel], rgb[(row1 + x1) * 3 + channel], fx);
        return float.Lerp(top, bottom, fy);
    }
}
