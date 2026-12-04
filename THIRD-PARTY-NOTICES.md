# Third-party notices

Nidus Vision's own source code is released under the [MIT License](LICENSE). The repository and the Docker image also contain third-party components under their own licences, listed below.

## Person detection models

| Component | Location | Licence |
|---|---|---|
| Ultralytics YOLO26n (`yolo26n.onnx`) | `src/NidusVision.Web/models/` in the repo and `/app/models/` in the image | [GNU AGPL-3.0](src/NidusVision.Web/models/LICENSE-AGPL-3.0.txt) |
| PaddleDetection PP-PicoDet-S (`picodet-s-320.onnx`) | `src/NidusVision.Web/models/` in the repo and `/app/models/` in the image | [Apache-2.0](src/NidusVision.Web/models/LICENSE-Apache-2.0.txt) |

The model notices, source checkpoints, export formats, and redistribution terms are described in [the bundled model notice](src/NidusVision.Web/models/NOTICE.md). The image copies the notice and both licence texts next to the models.

## Other components in the Docker image

These are pulled in at build time from their upstream packages. Each one keeps its own licence:

| Component | Source | Licence |
|---|---|---|
| .NET / ASP.NET Core runtime | `mcr.microsoft.com/dotnet/aspnet` | MIT |
| ONNX Runtime | NuGet `Microsoft.ML.OnnxRuntime*`, PyPI `onnxruntime-openvino` | MIT |
| OpenVINO runtime libraries | PyPI `onnxruntime-openvino` | Apache-2.0 |
| FFmpeg | Debian `ffmpeg` package | LGPL-2.1-or-later / GPL-2.0-or-later (Debian build) |
| Angular, `@microsoft/signalr` | npm | MIT |

For the full licence texts of the Debian packages, see `/usr/share/doc/<package>/copyright` inside the image.
