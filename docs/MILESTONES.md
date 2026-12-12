# Milestones

This page states what is finished and what is only planned. Planned work is not a result.

The approved initial commit for Milestone 1 is [`b987c05`](https://github.com/ehsanmoamer/dotnet-onnx-inference-benchmark/commit/b987c0599923115fb22307fa0b4e83aea671bd75) (`b987c0599923115fb22307fa0b4e83aea671bd75`), message `Milestone 1: Verify ONNX Runtime ResNet-18`.

Related pages: [overview](RESEARCH_OVERVIEW.md), [protocol](RESEARCH_PROTOCOL.md), [Milestone 2 execution plan](MILESTONE2_EXECUTION_PLAN.md), [environment](EXPERIMENTAL_ENVIRONMENT.md).

## Milestone 1 — session and model verification

Status: **completed and approved.**

Completed work:

- .NET 10 console project and pinned SDK.
- Acquisition of ONNX Model Zoo `resnet18-v1-7.onnx`, with size and SHA-256 checked against the Model Zoo Git LFS object.
- CPU session configuration: `ORT_SEQUENTIAL`, intra-op threads 1, inter-op threads 1, `ORT_ENABLE_ALL`.
- Interface validation before inference: one input and one output, both float32 tensors, input compatible with `[N, 3, 224, 224]`, output compatible with `[N, 1000]`, and a dynamic batch axis on both.
- Batch size 1 inference: output shape `[1, 1000]`, all values finite. Result: PASS.
- Batch size 8 inference: output shape `[8, 1000]`, all values finite. Result: PASS.

These checks used a functional input generator inside the program. They did not create the official dataset and did not time a benchmark.

## Later milestones

The following items follow the approved roadmap. Status is stated per milestone.

### Milestone 2 — dataset infrastructure and N-selection

Status: **completed** (dataset infrastructure and N-selection). Expanded scope was researcher-approved. Detailed plan: [MILESTONE2_EXECUTION_PLAN.md](MILESTONE2_EXECUTION_PLAN.md). Dataset format: [DATASET_SPECIFICATION.md](DATASET_SPECIFICATION.md).

WP1 (deterministic generator, mapping, metadata, tests) is implemented.  
WP2 (Pilot-256 generation and integrity verification) is **complete**; see [PILOT256.md](PILOT256.md).  
WP3 (Sequential duration estimation / N-selection) **completed**: final sample count frozen at **N = 480** (duration-estimation only). See [WP3_N_SELECTION.md](WP3_N_SELECTION.md).

Approved Milestone 2 scope:

- Deterministic dataset generation using the approved PCG-XSH-RR 32 generator and float32 mapping (see the execution plan and [protocol](RESEARCH_PROTOCOL.md)).
- Pilot-256 generation, metadata/sidecar records, and SHA-256 identity (binaries outside Git / gitignored).
- A **limited** Sequential duration-estimation path for `T256`, `T1`, and `T2` (dataset-size selection only).
- The complete approved N-selection procedure, including the smaller-`N` tie-break when two candidates are equally close to 15 seconds.

Milestone 2 does **not** include:

- The full official S1–B32 timed study runner.
- Treating `T256` / `T1` / `T2` as official S1 repetitions, performance findings, or paired Speedup inputs.
- Concurrent or Batch strategy implementation.
- The official five-repetition campaign.

### Milestone 3 — Concurrent and Batch strategy implementation

Status: **completed** (implementation validation). Record: [MILESTONE3_CONCURRENT_BATCH.md](MILESTONE3_CONCURRENT_BATCH.md).

Implemented the Concurrent (`C2`, `C4`, `C8`) and Batch (`B1`, `B8`, `B16`, `B32`) strategies on the shared `InferenceSession` alongside the official Sequential (`S1`) baseline path, following the measurement boundaries in [RESEARCH_PROTOCOL.md](RESEARCH_PROTOCOL.md):

- **Sequential (`S1`):** official baseline path (`SequentialOfficialExecutor`); model loading, dataset loading, and Argmax stay outside the timed region. Distinct from Milestone 2's limited Sequential duration-estimation path.
- **Concurrent (`C2`, `C4`, `C8`):** private per-call tensors and `Task.Run` / `Task.WaitAll` inside the timed region (`ConcurrentExecutor`). `C8` is eight request-level workers, not a core-placement claim.
- **Batch (`B1`, `B8`, `B16`, `B32`):** one Batch path with batch preparation inside the timed region (`BatchStrategyExecutor`). B1 reference/repeatability CLI uses the same executor via `BatchSizeOneExecutor` facade (batch size 1).

Milestone 3 does **not** include official five-repetition benchmarking, Speedup publication, tolerance calibration, or B1 reference generation.

### Milestone 6 — records

Write raw rows immediately after each scenario, then derive paired Speedup and summaries without editing the raw rows. Randomize scenario order. Refuse an official run when the machine is not on AC power. M7 infrastructure implements dual Raw timing / deferred validation persistence and repetition manifests (see Milestone 7).

### Milestone 7 — official benchmark execution and analysis

Status: **empirical campaign completed** (G4–G8). Measured results and interpretation: [MILESTONE7_OFFICIAL_RESULTS.md](MILESTONE7_OFFICIAL_RESULTS.md).

Research decisions RD-1–RD-9 are closed ([M7_RD_CLOSURE.md](M7_RD_CLOSURE.md), [RESEARCH_PROTOCOL.md](RESEARCH_PROTOCOL.md)). Implementation plan: [MILESTONE7_EXECUTION_PLAN.md](MILESTONE7_EXECUTION_PLAN.md).

Pilot `T256` measurement and N-selection belong to **Milestone 2**.

## Supporting work: output correctness infrastructure

Supporting validity components (B1 reference store, deferred validation pool, `OutputCopyGuard`, paired Speedup gating, calibration helpers, M7 runner/persistence) are described in [OUTPUT_CORRECTNESS.md](OUTPUT_CORRECTNESS.md). Infrastructure completion is **not** completion of the official campaign.

## Open empirical item: numeric tolerance freeze

Exact `atol` / `rtol` **values** are not yet frozen. The selection **procedure** is approved (RD-1–RD-3). Calibration must still be executed and a frozen policy with approval evidence recorded before official benchmarking. Argmax agreement is a diagnostic, not a substitute.

Dataset generation and Milestone 1's finite-output checks do not close this item.
