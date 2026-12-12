# Comparative Performance Evaluation of Sequential, Concurrent, and Batch-Based CPU Inference Strategies Using ONNX Runtime and .NET

This repository holds the implementation and documentation for a controlled comparison of three CPU inference strategies in .NET: Sequential, Concurrent, and Batch. The runtime is ONNX Runtime with the CPU execution provider. The work is an academic research project. It is not a completed performance study.

## Research objective

The objective is to measure how execution strategy changes the wall-clock time and Throughput required to process one fixed inference workload.

The three strategies are:

- **Sequential:** one sample per inference call, each call after the previous call has finished.
- **Concurrent:** independent samples processed by a fixed number of request-level workers.
- **Batch:** several samples submitted together in one inference call.

Classification accuracy, model training, and GPU execution are outside the study.

## Current status

**Milestone 1–3 are complete** (session verification; N=480 freeze via WP3 duration estimation; strategy executors). Milestone 7 **software infrastructure** (session wrapper, gates, calibration tooling, official runner dry-run paths) is implemented; see [docs/MILESTONE7_EXECUTION_PLAN.md](docs/MILESTONE7_EXECUTION_PLAN.md).

No official performance benchmark has been conducted. This repository does not report Throughput, Speedup, scalability, or any other performance finding. The official 5×8 campaign is **not authorized**.

Numeric `atol`/`rtol` values are not frozen yet. The M7 selection procedure (RD-1–RD-9) is closed in [docs/RESEARCH_PROTOCOL.md](docs/RESEARCH_PROTOCOL.md) and [docs/M7_RD_CLOSURE.md](docs/M7_RD_CLOSURE.md).

## Verified technical environment

These versions were used for the Milestone 1 functional checks:

| Component | Version |
|---|---|
| Operating system | Windows 11, version 23H2, build 22631, x64 |
| .NET SDK | 10.0.301 (`global.json` disables roll-forward) |
| .NET runtime | 10.0.9 |
| Target framework | `net10.0` |
| ONNX Runtime | `Microsoft.ML.OnnxRuntime` 1.32.0, CPU package |

The session uses `ORT_SEQUENTIAL`, one intra-op thread, one inter-op thread, `ORT_ENABLE_ALL`, and the CPU execution provider. The machine description is in [docs/EXPERIMENTAL_ENVIRONMENT.md](docs/EXPERIMENTAL_ENVIRONMENT.md). Those hardware facts are specifications of the development computer. They are not inference measurements.

## Model

ONNX Model Zoo ResNet-18 v1, file `resnet18-v1-7.onnx`. The binary is not stored in Git.

| Item | Value |
|---|---|
| Model Zoo page | https://github.com/onnx/models/blob/main/validated/vision/classification/resnet/model/resnet18-v1-7.onnx |
| Download URL | https://media.githubusercontent.com/media/onnx/models/main/validated/vision/classification/resnet/model/resnet18-v1-7.onnx |
| Path after download | `models/resnet18-v1-7.onnx` |
| Size | 46,820,737 bytes |
| SHA-256 | `4e8f8653e7a2222b3904cc3fe8e304cd8b339ce1d05fd24688162f86fb6df52c` |

Milestone 1 read this interface from the loaded model:

- Input `data`: `float32`, dimensions `[-1, 3, 224, 224]`, symbolic batch name `N`
- Output `resnetv15_dense0_fwd`: `float32`, dimensions `[-1, 1000]`, symbolic batch name `N`

The batch dimension is dynamic. The program checks that metadata before inference.

## Repository structure

```text
docs/                  research documentation
models/                downloaded ONNX file (not committed)
presentation/          future slides and speaker notes
results/               future measurements, derived tables, and figures
src/ParallelInferenceResearch/
    Program.cs
    ParallelInferenceResearch.csproj
global.json
ParallelInferenceResearch.slnx
```

## Documentation

- [Research overview](docs/RESEARCH_OVERVIEW.md)
- [Research protocol](docs/RESEARCH_PROTOCOL.md)
- [Output correctness implementation](docs/OUTPUT_CORRECTNESS.md)
- [Milestone 2 execution plan](docs/MILESTONE2_EXECUTION_PLAN.md)
- [Dataset specification](docs/DATASET_SPECIFICATION.md)
- [Pilot-256 record](docs/PILOT256.md) (generated and verified; not a timing result)
- [WP3 N-selection record](docs/WP3_N_SELECTION.md) (duration estimation only; not an official benchmark)
- [Milestone 3 Concurrent/Batch implementation](docs/MILESTONE3_CONCURRENT_BATCH.md) (strategy executors; not an official benchmark)
- [Experimental environment](docs/EXPERIMENTAL_ENVIRONMENT.md)
- [Milestones](docs/MILESTONES.md)
- [References](docs/REFERENCES.md)
- [Presentation plan](presentation/README.md)

## Source, results, and presentation

- Source: [src/ParallelInferenceResearch/Program.cs](src/ParallelInferenceResearch/Program.cs)
- Results directory: [results/](results/raw/) (placeholders only; no benchmark output)
- Presentation directory: [presentation/](presentation/README.md) (no slides yet)

## Prerequisites

- .NET SDK 10.0.301
- Network access for the first package restore and for the model download

## Download and verify the model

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

The program prints the size and SHA-256 of the file it loads.

## Build and run

From the repository root:

```powershell
dotnet restore ParallelInferenceResearch.slnx
dotnet build ParallelInferenceResearch.slnx
dotnet run --project src/ParallelInferenceResearch
```

The program searches upward from its output directory for `models/resnet18-v1-7.onnx`. Another file may be passed as the first argument.

## Milestone 1 verification

These checks passed in the environment above. They confirm that the model loads and that two batch sizes run. They are not timing results.

| Check | Result |
|---|---|
| Interface validation | PASS |
| Batch size 1 inference, shape `[1, 1000]`, all values finite | PASS |
| Batch size 8 inference, shape `[8, 1000]`, all values finite | PASS |

The inputs for those two checks are a local functional generator. They are not the official research dataset. That dataset has not been generated.

## What this repository does not yet contain

- No official benchmark and no performance findings.
- No complete five-repetition timed study runner (M7). Strategy executors for S1/C2/C4/C8/B1/B8/B16/B32 are implemented (M3); see [docs/MILESTONE3_CONCURRENT_BATCH.md](docs/MILESTONE3_CONCURRENT_BATCH.md).
- No frozen numerical `atol`/`rtol` values (calibration pending).
- No presentation slides.

Frozen sample count from Milestone 2 duration estimation is **N = 480** (not a performance finding).

Supporting output-correctness infrastructure is present; see [docs/OUTPUT_CORRECTNESS.md](docs/OUTPUT_CORRECTNESS.md). The planned order of work is in [docs/MILESTONES.md](docs/MILESTONES.md).
