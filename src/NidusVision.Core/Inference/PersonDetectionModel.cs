namespace NidusVision.Core.Inference;

public static class PersonDetectionModel
{
    public const string Yolo26n = "yolo26n";
    public const string PicoDet = "picodet";

    public static bool IsSupported(string value) => value is Yolo26n or PicoDet;
}
