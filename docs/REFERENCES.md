# References

Sources used for the model, the runtime, the processor specification, and the .NET platform. This list does not cite benchmark papers, because this repository has no performance findings to support with secondary literature.

A source is listed only when its title and URL were checked. Nothing here is a placeholder citation with an invented author, date, or DOI.

## Model

- ONNX Model Zoo, ResNet documentation. The published title is "ResNet".
  https://github.com/onnx/models/blob/main/validated/vision/classification/resnet/README.md

- ONNX Model Zoo, ResNet-18 v1 file page. The page exposes the Git LFS pointer for `resnet18-v1-7.onnx`.
  https://github.com/onnx/models/blob/main/validated/vision/classification/resnet/model/resnet18-v1-7.onnx

- Download URL that returned the model bytes used in Milestone 1. This is the GitHub media host for that same LFS object.
  https://media.githubusercontent.com/media/onnx/models/main/validated/vision/classification/resnet/model/resnet18-v1-7.onnx

The Model Zoo README cites the residual-network papers that motivated the architecture. Those papers are not reproduced or re-cited here, because this repository does not evaluate their accuracy claims. Use the Model Zoo page above if those citations are needed.

## ONNX Runtime

- ONNX Runtime, "Thread management". Documents intra-op threads, inter-op threads, sequential and parallel execution, and graph optimization.
  https://onnxruntime.ai/docs/performance/tune-performance/threading.html

- ONNX Runtime, "Architecture" (high-level design). States that multiple threads may call `Run` on the same inference session, and that inputs must not be changed during the call.
  https://onnxruntime.ai/docs/reference/high-level-design.html

- ONNX Runtime C# API, `InferenceSession`.
  https://onnxruntime.ai/docs/api/csharp/api/Microsoft.ML.OnnxRuntime.InferenceSession.html

- ONNX Runtime C# API, `SessionOptions`.
  https://onnxruntime.ai/docs/api/csharp/api/Microsoft.ML.OnnxRuntime.SessionOptions.html

- ONNX Runtime C# API, `ExecutionMode`.
  https://onnxruntime.ai/docs/api/csharp/api/Microsoft.ML.OnnxRuntime.ExecutionMode.html

- NuGet Gallery, `Microsoft.ML.OnnxRuntime` 1.32.0. The package page states compatibility with .NET 9 and .NET Standard 2.0, and with higher frameworks.
  https://www.nuget.org/packages/Microsoft.ML.OnnxRuntime/1.32.0

- ONNX Runtime source, `InferenceSession::Run` in `inference_session.h`. The header comment states that multiple threads may run the method and that feeds must not be changed during execution. The line reference should be rechecked if the default branch moves.
  https://github.com/microsoft/onnxruntime/blob/main/onnxruntime/core/session/inference_session.h

## Processor

- Intel, "Intel Core i7-12650H Processor (24M Cache, up to 4.70 GHz) — Product Specifications". Lists 10 cores, 6 Performance-cores, 4 Efficient-cores, and 16 threads.
  https://www.intel.com/content/www/us/en/products/sku/226066/intel-core-i712650h-processor-24m-cache-up-to-4-70-ghz/specifications.html

An older product URL that used SKU 226079 returned HTTP 404 during planning. The SKU 226066 page above is the page that was available and that lists this processor.

## .NET

- Microsoft Learn, "What's new in .NET 10".
  https://learn.microsoft.com/dotnet/core/whats-new/dotnet-10/overview

- Microsoft Learn, `global.json` overview. Documents SDK version pinning.
  https://learn.microsoft.com/dotnet/core/tools/global-json

## Items left for later verification

- No peer-reviewed paper is cited yet. Add one only after the bibliographic record has been checked. Do not insert a title, author list, year, or DOI from memory.
- The ONNX Runtime C++ header link points at the default branch. Before a thesis citation, record the tag or commit that matches package 1.32.0 (`fab30a46491a40f5e4c968b80e8a59acbbb91b53` on the NuGet page for 1.32.0).
