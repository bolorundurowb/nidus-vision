using System.Diagnostics;
using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NidusVision.Core.Contracts;
using NidusVision.Core.Inference;
using NidusVision.Core.Models;
using NidusVision.Core.Options;
using NidusVision.Data;
using NidusVision.Web.Inference;

namespace NidusVision.Web.Settings;

public sealed class SettingsService(
    AppDbContext db, IOptions<StorageOptions> storage, ProcessCpuSampler cpu,
    StorageMetricsCache metricsCache, PersonDetectorSelection detector)
{
    private static readonly string AppVersion = typeof(SettingsService).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "unknown";

    public async Task<SettingsResponse> GetAsync(CancellationToken cancellationToken)
    {
        var row = await db.AppSettings.AsNoTracking().OrderBy(s => s.Id).FirstAsync(cancellationToken);
        return ToResponse(row);
    }

    public async Task<SettingsResponse> UpdateAsync(SettingsWriteRequest request, CancellationToken cancellationToken)
    {
        RequireDays(request.GeneralRetentionDays, nameof(request.GeneralRetentionDays));
        RequireDays(request.DetectionRetentionDays, nameof(request.DetectionRetentionDays));
        if (request.MaxStorageBytes is { } maxStorageBytes && maxStorageBytes < RetentionLimits.MinStorageBytes)
        {
            throw new ArgumentOutOfRangeException(
                nameof(request.MaxStorageBytes),
                "The storage cap must be at least 1 GB, or empty for no cap.");
        }

        if (!float.IsFinite(request.SampleFps))
        {
            throw new ArgumentOutOfRangeException(nameof(request.SampleFps), "Sample FPS must be a finite number.");
        }

        if (!float.IsFinite(request.ConfidenceThreshold))
        {
            throw new ArgumentOutOfRangeException(nameof(request.ConfidenceThreshold), "Confidence threshold must be a finite number.");
        }

        if (request.SegmentDurationSeconds is < SegmentDurationLimits.MinSegmentDurationSeconds
            or > SegmentDurationLimits.MaxSegmentDurationSeconds)
        {
            throw new ArgumentOutOfRangeException(
                nameof(request.SegmentDurationSeconds),
                $"Segment duration must be between {SegmentDurationLimits.MinSegmentDurationSeconds / 60} and {SegmentDurationLimits.MaxSegmentDurationSeconds / 60} minutes.");
        }

        if (request.PersonDetectionModel is { } selection && !PersonDetectionModel.IsSupported(selection))
        {
            throw new ArgumentOutOfRangeException(nameof(request.PersonDetectionModel), "Choose YOLO26n or PP-PicoDet.");
        }

        var row = await db.AppSettings.OrderBy(s => s.Id).FirstAsync(cancellationToken);
        row.GeneralRetentionDays = request.GeneralRetentionDays;
        row.DetectionRetentionDays = request.DetectionRetentionDays;
        row.MaxStorageBytes = request.MaxStorageBytes;
        row.InferenceEnabled = request.InferenceEnabled;
        row.SampleFps = InferenceLimits.ClampSampleFps(request.SampleFps);
        row.ConfidenceThreshold = InferenceLimits.ClampConfidence(request.ConfidenceThreshold);
        row.SegmentDurationSeconds = request.SegmentDurationSeconds;
        if (request.PersonDetectionModel is { } model)
        {
            row.PersonDetectionModel = model;
        }

        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(row);
    }

    private static void RequireDays(int days, string name)
    {
        if (days is < RetentionLimits.MinDays or > RetentionLimits.MaxDays)
        {
            throw new ArgumentOutOfRangeException(
                name,
                $"Retention must be between {RetentionLimits.MinDays} and {RetentionLimits.MaxDays} days.");
        }
    }

    public StorageMetrics GetStorageMetrics() => metricsCache.Get();

    public SystemMetricsResponse GetSystemMetrics()
    {
        using var process = Process.GetCurrentProcess();
        var storageMetrics = GetStorageMetrics();
        return new SystemMetricsResponse(
            cpu.Sample(process),
            process.WorkingSet64,
            GC.GetGCMemoryInfo().TotalAvailableMemoryBytes,
            DateTimeOffset.UtcNow - process.StartTime.ToUniversalTime(),
            null,
            storageMetrics,
            AppVersion);
    }

    private SettingsResponse ToResponse(AppSettings row)
    {
        var selection = row.PersonDetectionModel ?? PersonDetectionModel.Yolo26n;
        var (loading, error) = detector.GetStatus(selection);
        return new SettingsResponse(
            row.GeneralRetentionDays,
            row.DetectionRetentionDays,
            row.MaxStorageBytes,
            row.InferenceEnabled,
            row.SampleFps,
            row.ConfidenceThreshold,
            SegmentDurationLimits.ClampSegmentDuration(row.SegmentDurationSeconds),
            Path.GetFullPath(storage.Value.RecordingsDirectory),
            AppVersion,
            selection,
            detector.HasOverride,
            loading,
            error);
    }
}
