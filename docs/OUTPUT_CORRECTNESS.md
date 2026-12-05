# Output Correctness Validation — Implementation Notes

This document describes the implemented supporting validity infrastructure. It does **not** claim that calibration or an official benchmark has been completed.

## Approved research constraints

- Eight scenarios: `S1`, `C2`, `C4`, `C8`, `B1`, `B8`, `B16`, `B32`.
- **S1** is the Performance Speedup baseline.
- **B1** is the Output Correctness Reference.
- **C8** means eight request-level workers (no core-placement claims).
- Compare raw scores from `resnetv15_dense0_fwd` (no Softmax).
- Full correctness validation is outside timed `Execute`.
- `OutputCopyGuard` is a minimal timed-path safety copy helper, **not** the acceptance test.
- Common acceptance form (values pending calibration): `|x - r| <= atol + rtol * |r|`.

## Components

| Component | Role |
|---|---|
| `Validation/OutputCopyGuard.cs` | O(1) name/type/shape/count/bounds checks + contiguous copy inside `Execute` |
| `Validation/OutputReferenceStore.cs` | Content-addressed `reference-b1-<sha256>.bin`, `reference-b1.meta.json`, persistent `reference-b1.lock` |
| `Inference/BatchStrategyExecutor.cs` | Authoritative B1 (batch size 1) path; `BatchSizeOneExecutor` is an untimed facade over it for explicit reference/repeatability CLI |
| `Measurement/ValidationBufferPool.cs` | Option C pool: budget check, allocate, NaN pre-touch outside timing |
| `Validation/OutputComparer.cs` | Deferred structural + numerical + diagnostic checks |
| `Measurement/DeferredValidationRunner.cs` | Post-study validation over retained buffers |
| `Measurement/PairedSpeedupAggregator.cs` | Paired Speedup only when S1 and scenario are both valid in the same repetition |
| `Calibration/ToleranceCalibrationSupport.cs` | Calibration helpers; does **not** freeze official atol/rtol |

## Reference lifecycle

Artifacts live under a chosen directory (typically `results/processed/`):

- `reference-b1.lock` — persistent; never deleted during normal operations.
- `reference-b1-<sha256>.bin` — immutable payload.
- `reference-b1.meta.json` — single commit point.

**Explicit create / regenerate only.** Normal load never creates a reference.

```powershell
dotnet run --project src/ParallelInferenceResearch -- --create-reference --dataset <float32-nchw.bin> --reference-dir results/processed
dotnet run --project src/ParallelInferenceResearch -- --regenerate-reference --dataset <float32-nchw.bin> --reference-dir results/processed
dotnet run --project src/ParallelInferenceResearch -- --load-reference --dataset <float32-nchw.bin> --reference-dir results/processed
dotnet run --project src/ParallelInferenceResearch -- --check-repeatability --dataset <float32-nchw.bin> --reference-dir results/processed
```

Dataset identity for this implementation is the **file SHA-256** of an existing float32 NCHW blob. This repository does not generate official datasets here.

Readers acquire a shared lock, verify manifest + binary, copy logits into memory, then release the lock before any timed work. Writers hold an exclusive lock through regenerate and post-commit verification.

## Buffer lifecycle (Option C)

1. Fail-closed memory-budget check.
2. Allocate `R × 8` official buffers and NaN-pre-touch them.
3. Fixed preparation and scenario warm-up use **throwaway** buffers only.
4. Timed `Execute` writes only into the assigned official slot via `OutputCopyGuard`.
5. After the timed block, deferred validation runs.
6. Partial/`Execute` failures mark `BufferCompleteness.PartialOrFailed`; deferred validation always rejects those slots.

## Failure handling

### Implemented primitives

These behaviors exist in code today and do not require the full timed study runner:

- **Abort-class infrastructure failures:** invalid/unverifiable reference; memory-budget failure; exclusive/shared lock failure; create/load/regenerate identity or integrity failure.
- **B1 / reference operations:** explicit create, regenerate, and verified load; independent `--check-repeatability` against a loaded B1 store (structural gate when tolerance is pending; numerical gate only when a frozen probe/policy is supplied).
- **Poisoned buffers:** `Execute` / CopyGuard failure paths mark `BufferCompleteness.PartialOrFailed` (terminal; cannot return to `Complete`); deferred validation rejects those slots.
- **Status taxonomy:** `Valid`, `ValidWithDiagnosticNote`, `InvalidStructural`, `InvalidNumerical`, `PendingCalibration`, `Aborted`.
- **Summary gating:** only `Valid` and `ValidWithDiagnosticNote` are summary-eligible; `PendingCalibration` is structurally sound but not numerically accepted and is not summary-eligible.

### Deferred until the full timed study runner

The approved **hybrid** orchestration (abort global infrastructure failures; continue other scenarios after a scenario-local `Execute` failure while preserving raw timing rows; assign study-level `Aborted` when required) is **not** executable yet. Primitives above support that policy; the multi-scenario timed loop that applies it end-to-end is not implemented.

Do not treat this document as claiming the complete hybrid study loop already runs.

## Tolerance calibration (pending)

`TolerancePolicy.Pending` leaves `atol`/`rtol` unset. Structurally valid comparisons under a pending policy report `PendingCalibration` (not `InvalidStructural`) and remain ineligible for correctness-approved summaries until a frozen policy is supplied after an approved calibration procedure on the same hardware, .NET, and ONNX Runtime as official runs.

Do not fit thresholds to official benchmark results. Do not multiply observed errors by an arbitrary factor.

## Paired Speedup gating

`Speedup(r,X) = elapsed(r,S1) / elapsed(r,X)` only when both timing rows exist and both `(r,S1)` and `(r,X)` are summary-eligible. Exclusions are reported by reason. Raw timing rows are not deleted.

## What is not implemented yet

- Full five-repetition timed study runner loop (hybrid orchestration). Strategy executors themselves are implemented in Milestone 3; see [MILESTONE3_CONCURRENT_BATCH.md](MILESTONE3_CONCURRENT_BATCH.md).
- Execution of calibration or official benchmarks.
- Frozen production `atol`/`rtol` values.
- On-disk B1 reference for the frozen N = 480 dataset (generate explicitly when authorized).
