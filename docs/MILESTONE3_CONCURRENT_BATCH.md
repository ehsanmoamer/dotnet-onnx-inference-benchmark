# Milestone 3 — Concurrent and Batch Strategy Implementation

**Status:** Implementation validation **completed** for the eight approved scenarios.  
This milestone prepares the **study execution infrastructure**. It does **not** produce official performance results, Speedup rankings, or a preferred strategy.

Related: [RESEARCH_PROTOCOL.md](RESEARCH_PROTOCOL.md), [MILESTONES.md](MILESTONES.md), [OUTPUT_CORRECTNESS.md](OUTPUT_CORRECTNESS.md), [WP3_N_SELECTION.md](WP3_N_SELECTION.md).

## Scope boundary

| In scope (M3) | Out of scope |
|---|---|
| Official `S1` Execute path (distinct from WP3 duration estimation) | Official five-repetition campaign (M7) |
| Concurrent `C2` / `C4` / `C8` | Changing ORT intra-op / inter-op threads |
| Batch `B1` / `B8` / `B16` / `B32` | Core affinity / worker-to-core placement claims |
| Same-strategy warm-up helper | Tolerance calibration / freezing `atol`/`rtol` |
| Integration with `OutputCopyGuard` and official buffer slots | B1 reference generation |
| Behavioral tests | Reporting Throughput / Speedup findings |

Frozen dataset size from Milestone 2 remains **N = 480**. M3 does not regenerate datasets or alter that SHA.

## Approved scenarios

| ID | Strategy | Workers | Batch size | Executor |
|---|---|---:|---:|---|
| S1 | Sequential | 1 | 1 | `SequentialOfficialExecutor` |
| C2 | Concurrent | 2 | 1 | `ConcurrentExecutor` |
| C4 | Concurrent | 4 | 1 | `ConcurrentExecutor` |
| C8 | Concurrent | 8 | 1 | `ConcurrentExecutor` |
| B1 | Batch | 1 | 1 | `BatchStrategyExecutor` |
| B8 | Batch | 1 | 8 | `BatchStrategyExecutor` |
| B16 | Batch | 1 | 16 | `BatchStrategyExecutor` |
| B32 | Batch | 1 | 32 | `BatchStrategyExecutor` |

Dispatch: `ScenarioExecutor` + `ScenarioCatalog` (fixed metadata; no new scenarios).

**Roles unchanged:** `S1` = Performance Speedup baseline; `B1` = Output Correctness Reference scenario identity.  
**B1 authority:** the single Batch implementation is `BatchStrategyExecutor` with batch size 1. `BatchSizeOneExecutor` is only an untimed facade that delegates to that path for explicit reference/repeatability CLI operations (no separate inference loop).

## Architecture

```text
ScenarioExecutor
├── SequentialOfficialExecutor   (S1)
├── ConcurrentExecutor           (C2/C4/C8)
└── BatchStrategyExecutor        (B1/B8/B16/B32)

Shared:
  ModelContract.CreateApprovedSessionOptions()
  FlatFloat32Dataset
  OutputCopyGuard.CopyVerified
  OfficialBufferSlot (optional MarkComplete / MarkPartialOrFailed)
  WorkloadPartition (Concurrent contiguous ranges)
```

### Session configuration (unchanged)

- Execution mode: `ORT_SEQUENTIAL`
- Intra-op threads: 1
- Inter-op threads: 1
- Graph optimization: `ORT_ENABLE_ALL`
- CPU execution provider

Concurrent parallelism is **request-level** (`Task.Run` workers), not ORT thread-pool scaling.

### Timing boundary (for later official use)

**Outside timed Execute:** approved `SessionOptions` validation, shared destination/dataset preconditions, Concurrent partition construction/validation, session/model load, dataset load, buffer allocation / NaN pre-touch, preparation, same-strategy warm-up (`ScenarioExecutor.WarmUp`), Argmax, deferred correctness, CSV/summaries.

**Inside timed Execute:** tensor wrap / batch view preparation, `InferenceSession.Run`, `OutputCopyGuard` copy, per-call dispose, and for Concurrent also `Task.Run` + `Task.WaitAll` (including drain-wait after cancel/fault so Execute does not return while workers still write).

M3 records `ScenarioExecuteResult.Elapsed` when `timeIt: true` for infrastructure checks only. Those durations are **not** official S1–B32 study rows and must not be published as performance findings.

### Concurrent resource model

- Contiguous partitions: worker `w` owns `[w * (N/W), (w+1) * (N/W))`.
- Each worker creates its own input tensors and `using` results; no sharing of mutable per-call tensors across workers.
- Destination writes use disjoint sample offsets into a preallocated buffer (thread-safe by non-overlap).
- `N` must be divisible by the worker count (480 is).

### Batch resource model

- One `Run` per batch with input shape `[B, 3, 224, 224]`.
- Contiguous sample-major storage → `Memory` view (no extra copy solely to create work).
- Output copied with `expectedBatchSize = B`.
- Partial final batches are **rejected** (`sampleCount % batchSize != 0`).

### Errors and cancellation

- Any failure while an `OfficialBufferSlot` is attached → `MarkPartialOrFailed` (terminal; cannot later `MarkComplete`).
- Concurrent worker failure → wrapped failure; incomplete work is not reported as success; started workers are drained before return.
- Cancellation stops new sample work cooperatively, then drains started workers before return so the destination is not written after Execute exits; slot marked partial/failed when attached.
- Preconditions (approved session options, buffer size, divisibility) fail closed **before** Stopwatch start.
- `FlatFloat32Dataset.CreateInMemory` is test-only; official M7 identity must use on-disk `Load` + SHA-256 (`ExecutorPreconditions.RequireOnDiskDatasetIdentity`).

## Correctness integration

| Piece | M3 status |
|---|---|
| `OutputCopyGuard` on every `Run` | Used by all three executors |
| Official slot completeness | Supported |
| `DeferredValidationRunner` / `OutputComparer` | Compatible; not invoked by M3 executors themselves |
| B1 reference store | Not generated in M3 |
| Frozen `atol`/`rtol` | Still pending calibration |
| `PendingCalibration` | Remains non-summary-eligible (not Valid) |

After calibration and B1 reference exist, callers can run each scenario into pool slots and validate outside the stopwatch.

## Tests

Covered behaviors include:

- Scenario catalog matches the eight approved IDs and configurations
- N = 480 divisibility for all workers/batch sizes
- Partition coverage (no gaps/duplicates)
- Live-model runs for C2/C4/C8 and B1/B8/B16/B32 (when `models/resnet18-v1-7.onnx` is present)
- B1 reference facade delegates to `BatchStrategyExecutor` (batch size 1); identical buffers without tolerance
- Timing-boundary phase log: preconditions/partition setup before `TimingStarted`
- Worker failure injected **after** all workers enter `RunPartition`; cancel after workers start; drain before return; no post-return destination writes
- Missing ONNX model fails prerequisites (no silent skip/pass)
- Non-approved `SessionOptions` rejected before timing
- All eight scenarios via `ScenarioExecutor` with approved session options
- Pending calibration remains non-eligible

## Explicit non-claims

- No official benchmark was executed.
- No strategy is declared faster.
- N = 480 and the frozen dataset SHA were not changed.
- WP3 `T256`/`T1`/`T2` are not performance inputs.
- Implementation validation ≠ official performance benchmark.
