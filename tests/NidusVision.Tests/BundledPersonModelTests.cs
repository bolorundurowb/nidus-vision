using Microsoft.Extensions.Logging.Abstractions;
using NidusVision.Core.Inference;
using NidusVision.Inference;

namespace NidusVision.Tests;

[Collection("Person model environment")]
public sealed class BundledPersonModelTests
{
    [Theory]
    [InlineData(PersonDetectionModel.Yolo26n)]
    [InlineData(PersonDetectionModel.PicoDet)]
    public void BundledModelLoadsAndRunsOnALetterboxedFrame(string selection)
    {
        using var detector = new HumanDetector(NullLogger<HumanDetector>.Instance, AppContext.BaseDirectory, selection);
        detector.IsAvailable.Must().Be(true);
        if (selection == PersonDetectionModel.PicoDet
            && OnnxExecutionProviders.ActiveProfileName == OnnxExecutionProviders.DirectMlProfile)
        {
            detector.ExecutionProvider.Must().Be(OnnxExecutionProviders.Cpu);
        }

        var rgb = new byte[640 * 640 * 3];
        detector.Detect(rgb, 640, 640, 1280, 720, 0.6f).Must().BeEmpty();
    }
}
