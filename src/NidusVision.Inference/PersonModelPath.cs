using NidusVision.Core.Inference;

namespace NidusVision.Inference;

public static class PersonModelPath
{
    public const string EnvironmentVariable = "NIDUS_PERSON_MODEL";

    public static string? CustomPath => Environment.GetEnvironmentVariable(EnvironmentVariable) is { Length: > 0 } path
        ? path : null;

    internal static string FileName(string selection) => selection switch
    {
        PersonDetectionModel.Yolo26n => "yolo26n.onnx",
        PersonDetectionModel.PicoDet => "picodet-s-320.onnx",
        _ => throw new ArgumentOutOfRangeException(nameof(selection))
    };

    internal static string? Resolve(string? contentRoot, string fileName)
    {
        foreach (var candidate in Candidates(contentRoot, fileName))
        {
            if (File.Exists(candidate))
            {
                return Path.GetFullPath(candidate);
            }
        }

        return null;
    }

    private static IEnumerable<string> Candidates(string? contentRoot, string fileName)
    {
        if (!string.IsNullOrWhiteSpace(contentRoot))
        {
            yield return Path.Combine(contentRoot, "models", fileName);
        }

        yield return Path.Combine(AppContext.BaseDirectory, "models", fileName);
        yield return Path.Combine(Environment.CurrentDirectory, "models", fileName);
    }
}
