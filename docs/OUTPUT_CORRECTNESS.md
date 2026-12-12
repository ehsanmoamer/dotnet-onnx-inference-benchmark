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
- Common acceptance form (RD-2/RD-3): `|x - r| <= atol + rtol * |r|` with **no** near-zero special cases. Numeric values remain unset until a frozen policy with approval evidence exists (G4).
- Calibration/confirmation partitions (RD-1): samples 0–95 / 96–479 on frozen N=480.
- G6 is a hard pre-campaign gate (RD-5). Official campaign not authorized by infrastructure alone.

## Components

| Component | Role |
|---|---|
| `Inference/ApprovedInferenceSession.cs` | Official Session+options factory/wrapper; owns disposal (Session before Options) |
| `Validation/OutputCopyGuard.cs` | O(1) name/type/shape/count/bounds checks + contiguous copy inside `Execute` |
| `Validation/OutputReferenceStore.cs` | Content-addressed `reference-b1-<sha256>.bin`, `reference-b1.meta.json`, persistent `reference-b1.lock` |
| `Validation/B1ReferenceWorkflow.cs` | Explicit untimed B1 create/verify via approved wrapper + BatchStrategy B1 |
| `Inference/BatchStrategyExecutor.cs` | Authoritative B1 (batch size 1) path; `BatchSizeOneExecutor` is an untimed facade over it for explicit reference/repeatability CLI |
| `Measurement/FrozenDatasetIdentity.cs` | Normative N=480 SHA/length/metadata gate for official path |
| `Measurement/ValidationBufferPool.cs` | Option C pool: budget check, allocate, NaN pre-touch outside timing |
| `Validation/OutputComparer.cs` | Deferred structural + numerical + diagnostic checks |
| `Measurement/DeferredValidationRunner.cs` | Post-study validation over retained buffers |
| `Measurement/G6ConfirmationGate.cs` | Hard confirmation-partition gate for all eight scenarios |
| `Measurement/OfficialBenchmarkRunner.cs` | 5×8 runner infrastructure; official timed Execute disabled without G8 authorization; `--m7-dry-run` |
| `Persistence/*` | Repetition manifests, immutable Raw timing records, deferred validation records |
| `Measurement/PairedSpeedupAggregator.cs` | Paired Speedup only when S1 and scenario are both valid in the same repetition |
| `Calibration/*` | Partition specs, candidate evaluation/reporting; does **not** silently freeze official atol/rtol |
| `Validation/FrozenTolerancePolicyDocument.cs` | Durable frozen policy load/verify (requires approval evidence) |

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

### Official runner / Raw persistence (M7 infrastructure)

`OfficialBenchmarkRunner` implements gate preflight, repetition-manifest durability before timing, dual Raw/validation persistence, and RD-6 fail-closed abort (no resume). **Official timed Execute remains disabled** unless a separate G8 authorization is present; `--m7-dry-run` never produces official performance rows.

Raw timing records require usable `elapsedMs`, reference the persisted repetition manifest, and never include deferred validation status. Raw persistence failure aborts the campaign and preserves earlier Raw files.

## Tolerance calibration (procedure closed; values pending)

Procedure and reporting rules are closed (RD-1–RD-3). `TolerancePolicy.Pending` still leaves numeric `atol`/`rtol` unset until a `FrozenTolerancePolicyDocument` with explicit approval evidence is loaded (G4). Structurally valid comparisons under a pending policy report `PendingCalibration` and are not summary-eligible.

Do not fit thresholds to official benchmark results. Do not multiply observed errors by an arbitrary factor. Confirmation failures must not auto-enlarge tolerances (RD-2).

## Paired Speedup gating

`Speedup(r,X) = elapsed(r,S1) / elapsed(r,X)` only when both timing rows exist and both `(r,S1)` and `(r,X)` are summary-eligible. Exclusions are reported by reason. Raw timing rows are not deleted.

## What is not done yet (empirical / authorization)

- Execution of calibration observations on the frozen N=480 dataset.
- On-disk B1 reference artifact for frozen N=480 (explicit create when authorized; RD-4/RD-8).
- Frozen production `atol`/`rtol` values with approval evidence (G4).
- G6 confirmation evidence under that frozen policy.
- G8 authorization and the official 5×8 timed campaign.
