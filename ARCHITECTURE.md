# Architecture

Nidus Vision is a self-hosted NVR: one ASP.NET Core host, an Angular SPA, SQLite, FFmpeg for RTSP ingest, and ONNX person detection.

## Runtime shape

```mermaid
flowchart LR
  Cameras[IP cameras RTSP] --> Ingest[CameraIngestHostedService]
  Ingest --> Disk[Configurable MP4 segments]
  Ingest --> Broker[DetectionFrameBroker]
  Broker --> Detect[DetectionHostedService]
  Detect --> SQLite[(SQLite WAL)]
  Disk --> SQLite
  Browser[Angular SPA] --> API[ASP.NET Core]
  Browser --> Hub[SignalR status]
  API --> SQLite
  API --> Live[FFmpeg live fMP4]
  API --> Disk
```

In production Docker, the Angular build is copied into `wwwroot` and served from the same process as the API. In local development the API runs on port **6438** and `ng serve` on **4200** proxies `/api`, `/health`, and `/hubs`.

## Projects

| Project | Role |
|---|---|
| `src/NidusVision.Web` | ASP.NET Core host: HTTP APIs, SignalR, hosted workers, SPA fallback |
| `src/NidusVision.Client` | Angular 22 SPA (monitor, recordings, cameras, settings) |
| `src/NidusVision.Core` | Entities, options, timeline merge, retention planner, RTSP helpers |
| `src/NidusVision.Data` | EF Core SQLite, migrations, retention worker |
| `src/NidusVision.Streaming` | FFmpeg process wrappers (ingest, probe, live) |
| `src/NidusVision.Inference` | ONNX person detector, YOLO decode, execution-provider selection |
| `tests/NidusVision.Tests` | xUnit: timeline, retention, ROI, YOLO, reconnect, recordings |

`NidusVision.Web` references Core, Data, Streaming, and Inference. ONNX Runtime native packages are mutually exclusive; the provider is chosen at build time via `OnnxRuntimeProvider`.

## Data

SQLite file: `{Storage:DataDirectory}/{Storage:DatabaseFileName}` (default `data/nidus.db`), WAL + `busy_timeout=5000`. Camera password keys live in `{Storage:DataDirectory}/keys` so they stay with the data volume across container recreates.

| Entity | Purpose |
|---|---|
| `Camera` | Name, location, RTSP URLs, credentials, transport, enabled, recording on/off, last probe stats |
| `RecordingSegment` | MP4 path, time range, size, human flag, thumbnail, finalized |
| `DetectionInterval` | Presence window with confidence and optional boxes |
| `AppSettings` | Retention days, storage cap, inference on/off, sample FPS, threshold |
| `LocalUser` | Single admin password hash |

Recordings live under `{Storage:RecordingsDirectory}/{cameraId}-{camera-slug}/`. Finished MP4s sit in a `yyyy-MM-dd` folder named from the UTC timestamp in the file. The segment FFmpeg is still writing stays in the camera folder until it is finalized. Segment duration is configured per setting (default 15 min, min 5 min, max 30 min) via `AppSettings.SegmentDurationSeconds`.

On startup the host migrates the database, resets camera status to offline, and deletes leftover files from the retired events directory if `Storage:EventsDirectory` is still configured.

## HTTP and realtime

Cookie auth after first-visit password setup (`POST /api/auth/...`).

- `UseForwardedHeaders` runs first in the pipeline. It honours `X-Forwarded-For`/`-Proto` only from loopback and from `ReverseProxy:KnownProxies` / `ReverseProxy:KnownNetworks` (`ReverseProxySupport`).
- The cookie is `SameAsRequest` Secure, so behind a trusted TLS proxy it is marked Secure.
- `LoginThrottle` reserves a slot per client before the password hash is checked, so parallel requests can't slip past the limit. It groups IPv6 clients by /64 and prunes expired entries.

Endpoints:

- `/health`
- `/api/cameras`, `/api/settings`
- Live MSE stream (`MapLiveEndpoints`)
- Timeline + recording library (`MapTimelineEndpoints`, `MapRecordingEndpoints`)
- SignalR `/hubs/status` for camera online/recording/offline

When `wwwroot` exists (Docker / published SPA), static files and `index.html` fallback are enabled.

The SPA routes: `/login`, `/monitor`, `/recordings`, `/cameras`, `/settings`.

## Ingest and live

`CameraIngestHostedService` polls enabled cameras and keeps one FFmpeg run per camera. A fingerprint of URL, credentials, transport, sample-FPS, and segment duration restarts the process when those change.

Each run:

1. Probes the RTSP URL.
2. Records a pass-through MP4 segment (copy, no re-encode when possible).
3. Optionally samples low-FPS RGB frames from the **same** RTSP connection and publishes them to `DetectionFrameBroker`.

Reconnect uses exponential backoff. Live view is a separate FFmpeg process producing fMP4 for Media Source Extensions in the browser.

Camera RTSP URLs must be reachable from the process (container). Use a LAN IP, not `127.0.0.1`. Streams on the Docker host can use `host.docker.internal`.

## Detection

`DetectionHostedService` drains the frame broker on a short timer so a slow model cannot stall capture.

- SQLite stores the model selection. The ingest supervisor applies it on its next pass. YOLO26n is the default, PP-PicoDet is the alternative, and `NIDUS_PERSON_MODEL` takes precedence with the existing YOLOv8 decoder. The model files and licence texts publish together under `models/`. See [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
- YOLO26n decodes end-to-end COCO detections and reverses letterboxing. PP-PicoDet crops the shared ingest padding, resizes and normalizes the image for its 320×320 input, and reads its postprocessed boxes in source-image coordinates. Both filter for the person class and apply the configured confidence threshold.
- PP-PicoDet uses the CPU with the Windows DirectML profile because DirectML can return empty results for its postprocessing graph.
- `DetectionPresenceTracker` opens/closes `DetectionInterval` rows instead of writing one row per frame.
- `FrameMotionGate` skips a frame when the content rectangle is unchanged since the last model run. A skip is not a miss, and `EndUtc` advances only when the model runs and still sees someone. The quiet-frame gap is at least 2 seconds while an interval is open and at least 10 seconds when it is not, and only when that camera is drained on time. Closing takes three empty model runs, about four seconds after the person leaves when the loop keeps up, so a following visitor inside that window shares one interval and one `HasHuman` span. A burned-in clock or night noise keeps the model on every sample.
- Segments can be marked `HasHuman` when intervals overlap them.

### ONNX execution providers

Providers are compile-time exclusive (`OnnxRuntimeProvider`):

| Value | Typical use |
|---|---|
| `DirectML` | Windows local default, then CPU |
| `OpenVino` | Docker / Intel iGPU via `/dev/dri`, then CPU |
| `Cuda` | NVIDIA GPU, then CPU |
| `Cpu` | CPU only |

`OnnxExecutionPlanner` tries GPU+CPU, then CPU. Missing `/dev/dri` skips the OpenVINO GPU attempt.

Docker copies OpenVINO native libs from a Python ONNX Runtime OpenVINO wheel into the ASP.NET image.

## Background work besides ingest

- `ThumbnailWorker` + `VideoThumbnailExtractor` generate JPEG thumbnails for segments.
- `RetentionWorker` applies `RetentionPlanner` using an age limit and an optional storage cap. Detection-tagged footage is kept longer.

## Docker

`docker/Dockerfile` builds the Angular SPA, publishes the web project with `OnnxRuntimeProvider=OpenVino`, installs FFmpeg, and listens on **6438**. Compose maps `/dev/dri` and `video`/`render` GIDs (`44`/`109`). Check the host GIDs with `ls -l /dev/dri`. Volumes: `nidus-data`, `nidus-recordings`. `nidus-events` is a one-upgrade mount for deleting old event clips.

## Local development

Requires .NET 11 SDK, Node.js 26, and FFmpeg on `PATH` or `FFMPEG_PATH`.

```bash
dotnet tool restore
dotnet run --project src/NidusVision.Web
```

```bash
cd src/NidusVision.Client
npm install
npm start
```

API: http://localhost:6438. UI: http://localhost:4200.

```bash
dotnet test NidusVision.slnx
dotnet run --project src/NidusVision.Web
# Windows default: DirectML then CPU

dotnet test NidusVision.slnx -p:OnnxRuntimeProvider=Cpu
dotnet publish src/NidusVision.Web/NidusVision.Web.csproj -c Release -p:OnnxRuntimeProvider=OpenVino
dotnet publish src/NidusVision.Web/NidusVision.Web.csproj -c Release -p:OnnxRuntimeProvider=Cuda
dotnet publish src/NidusVision.Web/NidusVision.Web.csproj -c Release -p:OnnxRuntimeProvider=DirectML
```

CI (`.github/workflows/ci.yml`) builds and tests the solution, builds the Angular app, and builds the Docker image without pushing.
