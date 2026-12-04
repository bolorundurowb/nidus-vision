# Bundled person detection models

Both COCO-trained ONNX models are distributed with Nidus Vision. The detector uses the COCO `person` class (index 0).

| Runtime asset | Upstream source | Runtime export | Licence |
|---|---|---|---|
| `yolo26n.onnx` | [Ultralytics YOLO26n checkpoint, assets v8.4.0](https://github.com/ultralytics/assets/releases/download/v8.4.0/yolo26n.pt) | FP32, ONNX opset 17, static `[1,3,640,640]` RGB input, end-to-end `[1,300,6]` output | [GNU AGPL-3.0](LICENSE-AGPL-3.0.txt) |
| `picodet-s-320.onnx` | [PaddleDetection PP-PicoDet-S LCNet COCO 320 postprocessed ONNX](https://paddledet.bj.bcebos.com/deploy/third_engine/picodet_s_320_lcnet_postprocessed.onnx) | FP32, ONNX opset 11, 320×320 RGB input, scale factors and embedded multiclass NMS | [Apache-2.0](LICENSE-Apache-2.0.txt) |

## Ultralytics YOLO26n

Ultralytics provides the checkpoint and its [source code and training configuration at v8.4.0](https://github.com/ultralytics/ultralytics/tree/v8.4.0). The checkpoint SHA-256 is `9b09cc8bf347f0fc8a5f7657480587f25db09b34bf33b0652110fb03a8ad4fef`.

Nidus Vision exported the checkpoint using Ultralytics 8.4.0, PyTorch 2.5.1+cpu, and ONNX 1.17.0.

```sh
yolo export model=yolo26n.pt format=onnx imgsz=640 opset=17 simplify=False nms=False device=cpu
```

The bundled ONNX SHA-256 is `a97ba3ff13018cb0974f8a8dc9ca1699523c9af29c821759f2e3cfe2d5481d57`. The export includes a timestamp in its metadata, so re-exporting can change the file hash.

For redistribution under AGPL-3.0, retain the licence and notices and meet the licence's corresponding source requirements. Ultralytics also offers an Enterprise licence. [Ultralytics licensing](https://www.ultralytics.com/license)

## PaddleDetection PP-PicoDet

The PaddlePaddle Authors publish the model from [PaddleDetection release/2.8](https://github.com/PaddlePaddle/PaddleDetection/tree/release/2.8/configs/picodet) with its [Apache-2.0 licence](https://github.com/PaddlePaddle/PaddleDetection/blob/release/2.8/LICENSE). The downloaded ONNX SHA-256 is `09fc88131be8ad224f13739a5cf8fc838600d76a77539af7f0400fa90506c5f3`.

Nidus Vision used ONNX 1.17.0 to remove duplicate graph input declarations for embedded initializers and remove unused initializers. It also set the input batch size to one and corrected the post-NMS output to declare a variable number of boxes. The operators and weights used for inference are unchanged. The bundled ONNX SHA-256 is `338747ec4453223666127a895b26f8fd81bc2b2497a82f52f402331259a428d4`.

Keep the Apache-2.0 licence, attribution, and change notice with redistributed copies.
