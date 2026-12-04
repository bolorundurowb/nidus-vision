import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';

export type PersonDetectionModel = 'yolo26n' | 'picodet';

export interface SettingsDto {
  generalRetentionDays: number;
  detectionRetentionDays: number;
  maxStorageBytes: number | null;
  inferenceEnabled: boolean;
  sampleFps: number;
  confidenceThreshold: number;
  segmentDurationSeconds: number;
  personDetectionModel: PersonDetectionModel;
}

export interface SettingsReadDto extends SettingsDto {
  recordingsDirectory: string;
  version: string;
  customPersonModel: boolean;
  personModelLoading: boolean;
  personModelError: string | null;
}

export interface MetricsDto {
  cpuPercent: number;
  memoryUsedBytes: number;
  memoryTotalBytes: number;
  uptime: string;
  inferenceLatencyMs: number | null;
  storage: { usedBytes: number; totalBytes: number; recordingBytes: number; databaseBytes: number };
  version: string;
}

@Injectable({ providedIn: 'root' })
export class SettingsApi {
  private readonly http = inject(HttpClient);
  get() { return firstValueFrom(this.http.get<SettingsReadDto>('/api/settings')); }
  save(body: SettingsDto) { return firstValueFrom(this.http.put<SettingsReadDto>('/api/settings', body)); }
  metrics() { return firstValueFrom(this.http.get<MetricsDto>('/api/system/metrics')); }
}
