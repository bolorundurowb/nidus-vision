namespace NidusVision.Core.Contracts;

public sealed record SettingsResponse(
    int GeneralRetentionDays,
    int DetectionRetentionDays,
    long? MaxStorageBytes,
    bool InferenceEnabled,
    float SampleFps,
    float ConfidenceThreshold,
    int SegmentDurationSeconds,
    string RecordingsDirectory,
    string Version,
    string PersonDetectionModel,
    bool CustomPersonModel,
    bool PersonModelLoading,
    string? PersonModelError);

public sealed record SettingsWriteRequest(
    int GeneralRetentionDays,
    int DetectionRetentionDays,
    long? MaxStorageBytes,
    bool InferenceEnabled,
    float SampleFps,
    float ConfidenceThreshold,
    int SegmentDurationSeconds,
    string? PersonDetectionModel = null);

public sealed record StorageMetrics(long UsedBytes, long TotalBytes, long RecordingBytes, long DatabaseBytes);

public sealed record SystemMetricsResponse(
    double CpuPercent,
    long MemoryUsedBytes,
    long MemoryTotalBytes,
    TimeSpan Uptime,
    double? InferenceLatencyMs,
    StorageMetrics Storage,
    string Version);
