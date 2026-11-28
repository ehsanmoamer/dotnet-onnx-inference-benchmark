# Comparative Performance Evaluation of Sequential, Concurrent, and Batch-Based CPU Inference Strategies Using ONNX Runtime and .NET

Research project on how CPU inference execution strategy affects the time required to process a fixed workload. The implementation is a .NET console application using ONNX Runtime’s CPU execution provider.

## Research objective

The study compares three ways of executing the same ONNX model on CPU:

- **Sequential inference:** one sample at a time, each call starting after the previous call finishes.
- **Concurrent inference:** independent samples processed by several workers.
- **Batch-based inference:** several samples submitted together in one model call.

The question is about execution strategy and throughput. It is not a comparison of training methods or of classification accuracy.

## Current status

**Milestone 1 is complete.** The program loads ONNX Model Zoo ResNet-18, checks the model interface, and runs two functional inference checks.

No performance benchmark has been conducted. Throughput and speedup have not been measured. The sequential, concurrent, and batch benchmark strategies are not implemented yet.

## Verified environment

These versions were used for the Milestone 1 checks:

| Component | Version |
|---|---|
| Operating system | Windows x64 |
| .NET SDK | 10.0.301 (`global.json` disables roll-forward) |
| .NET runtime | 10.0.9 |
| Target framework | `net10.0` |
| ONNX Runtime package | `Microsoft.ML.OnnxRuntime` 1.32.0 (CPU package) |

Session settings used by the current program:

- Execution mode: `ORT_SEQUENTIAL`
- Intra-op threads: 1
- Inter-op threads: 1
- Graph optimization: `ORT_ENABLE_ALL`
- Execution provider: CPU

No GPU package is referenced.

## Model

The model is ONNX Model Zoo ResNet-18 v1, file `resnet18-v1-7.onnx`. It is not stored in Git.

| Item | Value |
|---|---|
| Model Zoo page | https://github.com/onnx/models/blob/main/validated/vision/classification/resnet/model/resnet18-v1-7.onnx |
| Download URL | https://media.githubusercontent.com/media/onnx/models/main/validated/vision/classification/resnet/model/resnet18-v1-7.onnx |
| Local file | `models/resnet18-v1-7.onnx` |
| Size | 46,820,737 bytes |
| SHA-256 | `4e8f8653e7a2222b3904cc3fe8e304cd8b339ce1d05fd24688162f86fb6df52c` |

The loaded interface, confirmed by Milestone 1, is:

- Input `data`: `float32`, dimensions `[-1, 3, 224, 224]`, symbolic batch name `N`
- Output `resnetv15_dense0_fwd`: `float32`, dimensions `[-1, 1000]`, symbolic batch name `N`

The batch dimension is dynamic. The program checks that fact from the model metadata before inference.

## Project structure

```text
global.json
ParallelInferenceResearch.slnx
README.md
models/
src/ParallelInferenceResearch/
    ParallelInferenceResearch.csproj
    Program.cs
```

`models/*.onnx` is ignored by Git. `bin/`, `obj/`, and IDE working files are ignored as well.

## Prerequisites

- .NET SDK 10.0.301
- Network access for the first NuGet restore and for the model download

## Download and verify the model

Create the `models` directory if it is not already present, then download the file named above. Do not rename it and do not convert it.

PowerShell:

```powershell
New-Item -ItemType Directory -Force -Path models
Invoke-WebRequest `
  -Uri "https://media.githubusercontent.com/media/onnx/models/main/validated/vision/classification/resnet/model/resnet18-v1-7.onnx" `
  -OutFile "models/resnet18-v1-7.onnx"
Get-FileHash -Algorithm SHA256 "models/resnet18-v1-7.onnx"
```

`curl`:

```bash
mkdir -p models
curl -L -o models/resnet18-v1-7.onnx \
  "https://media.githubusercontent.com/media/onnx/models/main/validated/vision/classification/resnet/model/resnet18-v1-7.onnx"
sha256sum models/resnet18-v1-7.onnx
```

Accept the file only when the SHA-256 digest is:

```text
4e8f8653e7a2222b3904cc3fe8e304cd8b339ce1d05fd24688162f86fb6df52c
```

The program also prints the size and SHA-256 of the file it loads.

## Build and run

From the repository root:

```powershell
dotnet restore ParallelInferenceResearch.slnx
dotnet build ParallelInferenceResearch.slnx
dotnet run --project src/ParallelInferenceResearch
```

The program searches upward from its output directory for `models/resnet18-v1-7.onnx`. A different file can be passed as the first argument.

A successful run prints `Interface validation: PASS`, `Test A: PASS`, `Test B: PASS`, and `Milestone 1 result: PASS`.

## Milestone 1 verification

The following checks passed on the verified environment above. They are functional checks. They are not timing results.

| Check | Result |
|---|---|
| Interface validation | PASS |
| Batch size 1 inference, shape `[1, 1000]`, all values finite | PASS |
| Batch size 8 inference, shape `[8, 1000]`, all values finite | PASS |

## Scope of the current code

- The model load and the two inference calls are feasibility tests.
- No warm-up protocol, repetition schedule, or result file has been implemented.
- No throughput or speedup figure is available.
- Sequential, concurrent, and batch execution strategies for the experiment have not been implemented.

## Roadmap

Later milestones are planned and are not complete:

1. A fixed deterministic dataset shared by every scenario.
2. A sequential baseline.
3. Concurrent workers on one shared session.
4. Batch execution, including a batch size of 1 on the batch path.
5. A measurement runner that stores raw results separately from derived summaries.
6. A pilot that selects the sample count, followed by the official repetitions.

The approved scenario list for that later experiment is sequential (1 worker), concurrent (2, 4, and 8 workers), and batch sizes 1, 8, 16, and 32. Those scenarios are not implemented in this repository yet.
