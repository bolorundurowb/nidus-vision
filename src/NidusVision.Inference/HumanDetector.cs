using Microsoft.Extensions.Logging;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using NidusVision.Core.Inference;

namespace NidusVision.Inference;

public sealed class HumanDetector : IHumanDetector, IDisposable
{
    public const float NmsIouThreshold = 0.45f;

    private readonly InferenceSession? _session;
    private readonly string _inputName = "";
    private readonly string _outputName = "";
    private readonly string _modelFormat;
    private readonly Lock _run = new();
    private readonly ILogger<HumanDetector> _logger;

    public HumanDetector(ILogger<HumanDetector> logger, string? contentRoot = null, string selection = PersonDetectionModel.Yolo26n)
    {
        _logger = logger;
        var customPath = PersonModelPath.CustomPath;
        _modelFormat = customPath is null ? selection : "custom";
        var asset = customPath is null ? PersonModelPath.FileName(selection) : PersonModelPath.EnvironmentVariable;
        try
        {
            var model = customPath is null ? PersonModelPath.Resolve(contentRoot, asset) : Path.GetFullPath(customPath);
            if (model is null || !File.Exists(model))
            {
                LoadError = $"Could not load {asset}. The model file is missing.";
                logger.LogWarning("{Error}", LoadError);
                return;
            }

            var preferred = OnnxExecutionProviders.Preferred;
            if (_modelFormat == PersonDetectionModel.PicoDet
                && OnnxExecutionProviders.ActiveProfileName == OnnxExecutionProviders.DirectMlProfile)
            {
                // DirectML can return empty post-NMS results for this graph on frames with people.
                preferred = [OnnxExecutionProviders.Cpu];
            }

            var attempts = OnnxExecutionPlanner.Plan(preferred, OnnxExecutionProviders.LinuxRenderDevicePresent());
            var loaded = OnnxExecutionPlanner.Execute(
                attempts,
                attempt => CreateSession(model, attempt),
                (attempt, ex) => logger.LogWarning(
                    ex,
                    "ONNX providers [{Chain}] failed for profile {Profile}; trying fallback.",
                    string.Join(" -> ", attempt.Providers),
                    OnnxExecutionProviders.ActiveProfileName));

            if (loaded is null)
            {
                throw new InvalidOperationException("All configured ONNX Runtime providers failed.");
            }

            _session = loaded.Session;
            _inputName = loaded.InputName;
            _outputName = loaded.OutputName;
            ExecutionProvider = loaded.Provider;
        }
        catch (Exception ex)
        {
            LoadError = $"Could not load {asset}. See the server log for details.";
            logger.LogWarning(ex, "{Error}", LoadError);
            _session?.Dispose();
            _session = null;
            ExecutionProvider = null;
        }
    }

    public bool IsAvailable => _session is not null;
    public string? LoadError { get; }
    public string? ExecutionProvider { get; private set; }

    public IReadOnlyList<BoundingBox> Detect(
        ReadOnlySpan<byte> rgb24, int width, int height, int sourceWidth, int sourceHeight, float threshold)
    {
        if (_session is null || width <= 0 || height <= 0 || sourceWidth <= 0 || sourceHeight <= 0
            || rgb24.Length != (long)width * height * 3)
        {
            return [];
        }

        var transform = LetterboxTransform.For(sourceWidth, sourceHeight);
        var alreadyLetterboxed = width == transform.InputSize && height == transform.InputSize;
        if (!alreadyLetterboxed && (width != sourceWidth || height != sourceHeight))
        {
            _logger.LogDebug(
                "Skipping frame with unexpected size {Width}x{Height} (source {SourceWidth}x{SourceHeight}).",
                width, height, sourceWidth, sourceHeight);
            return [];
        }

        if (_modelFormat == PersonDetectionModel.PicoDet)
        {
            var pixels = PicoDetInput.Pack(rgb24, width, height, transform);
            var (rows, _) = Run(CreatePicoDetInputs(_inputName, pixels, sourceWidth, sourceHeight));
            return PersonBoxDecoder.DecodePicoDet(rows, threshold, sourceWidth, sourceHeight);
        }

        var letterboxed = alreadyLetterboxed ? rgb24 : RgbLetterbox.Apply(rgb24, width, height, transform);
        var packed = RgbLetterbox.PackNchw(letterboxed, transform.InputSize, transform.InputSize);
        var (data, dims) = Run([CreateImageInput(_inputName, packed, transform.InputSize)]);
        if (_modelFormat == PersonDetectionModel.Yolo26n)
        {
            return PersonBoxDecoder.DecodeYolo26(data, threshold, transform);
        }

        var decoded = YoloV8Decoder.Decode(data, dims, threshold, transform);
        return NonMaxSuppression.Filter(decoded, NmsIouThreshold);
    }

    private (float[] Data, int[] Shape) Run(NamedOnnxValue[] inputs)
    {
        lock (_run)
        {
            using var results = _session!.Run(inputs, [_outputName]);
            var output = results.Single().AsTensor<float>();
            return (output.ToArray(), output.Dimensions.ToArray());
        }
    }

    public void Dispose() => _session?.Dispose();

    private void ValidateModel(InferenceSession session, NodeMetadata input, NodeMetadata output)
    {
        var size = _modelFormat == PersonDetectionModel.PicoDet ? PicoDetInput.Size : LetterboxTransform.DefaultInputSize;
        var shape = input.Dimensions;
        if (input.ElementType != typeof(float) || output.ElementType != typeof(float)
            || shape.Length != 4 || (shape[0] > 0 && shape[0] != 1) || (shape[1] > 0 && shape[1] != 3)
            || shape.Skip(2).Any(d => d > 0 && d != size))
        {
            throw new InvalidOperationException($"Expected a float RGB input at {size}×{size} and float detections.");
        }

        var outputShape = output.Dimensions;
        var valid = _modelFormat switch
        {
            PersonDetectionModel.Yolo26n => outputShape is [1, 300, 6],
            PersonDetectionModel.PicoDet => outputShape is [_, 6] && session.InputMetadata.Count == 2
                && session.InputMetadata.TryGetValue("scale_factor", out var scale) && scale.ElementType == typeof(float)
                && scale.Dimensions is [1, 2],
            _ => YoloV8Decoder.Describe(outputShape).Channels is < 0 or >= 5
        };
        if (!valid)
        {
            throw new InvalidOperationException($"Unexpected {_modelFormat} model output {FormatShape(outputShape)}.");
        }
    }

    private LoadedSession CreateSession(string model, OnnxSessionAttempt attempt)
    {
        using var options = new SessionOptions();
        foreach (var provider in attempt.Providers)
        {
            OnnxExecutionProviders.Append(options, provider);
        }

        var session = new InferenceSession(model, options);
        try
        {
            var picoDet = _modelFormat == PersonDetectionModel.PicoDet;
            var inputName = picoDet ? "image" : session.InputMetadata.Keys.Single();
            var outputName = picoDet ? "multiclass_nms3_0.tmp_0" : session.OutputMetadata.Keys.First();
            var input = session.InputMetadata[inputName];
            var output = session.OutputMetadata[outputName];
            ValidateModel(session, input, output);

            // Some providers can load a graph but fail when they run its dynamic operators.
            var size = picoDet ? PicoDetInput.Size : LetterboxTransform.DefaultInputSize;
            var inputs = picoDet
                ? CreatePicoDetInputs(inputName, PicoDetInput.Pack([0, 0, 0], 1, 1, LetterboxTransform.For(1, 1)), size, size)
                : [CreateImageInput(inputName, new float[3 * size * size], size)];
            using (session.Run(inputs, [outputName]))
            {
                _logger.LogInformation(
                    "Loaded ONNX person detector {Path} ({InputShape} -> {OutputShape}) with {Provider} (chain {Chain}).",
                    model, FormatShape(input.Dimensions), FormatShape(output.Dimensions),
                    attempt.Providers[0], string.Join(" -> ", attempt.Providers));
            }
            return new LoadedSession(session, inputName, outputName, attempt.Providers[0]);
        }
        catch
        {
            session.Dispose();
            throw;
        }
    }

    private static NamedOnnxValue CreateImageInput(string name, float[] pixels, int size) =>
        NamedOnnxValue.CreateFromTensor(name, new DenseTensor<float>(pixels, [1, 3, size, size]));

    private static NamedOnnxValue[] CreatePicoDetInputs(string name, float[] pixels, int sourceWidth, int sourceHeight)
    {
        var size = PicoDetInput.Size;
        var scale = new[] { size / (float)sourceHeight, size / (float)sourceWidth };
        return [
            CreateImageInput(name, pixels, size),
            NamedOnnxValue.CreateFromTensor("scale_factor", new DenseTensor<float>(scale, [1, 2]))
        ];
    }

    private sealed record LoadedSession(InferenceSession Session, string InputName, string OutputName, string Provider);

    private static string FormatShape(int[] dims) =>
        "[" + string.Join(',', dims.Select(d => d <= 0 ? "dyn" : d.ToString())) + "]";
}
