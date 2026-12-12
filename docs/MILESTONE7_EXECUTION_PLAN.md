# Milestone 7 — Official Benchmark Execution Plan

**Status:** Research decisions RD-1–RD-9 **closed**; M7 **software infrastructure implemented** (tests + non-performance dry-run).  
**Not authorized:** official 5×8 timed campaign; calibration observation execution; B1 N=480 artifact generation; numeric `atol`/`rtol` freeze (G4 empirical); G8.

**Companion decision record:** [M7_RD_CLOSURE.md](M7_RD_CLOSURE.md). Normative rules: [RESEARCH_PROTOCOL.md](RESEARCH_PROTOCOL.md).

**Baseline (implementation start HEAD):**

| Item | Value |
|---|---|
| Branch | `main` |
| HEAD (implementation start) | `636fab596b382b934dfe7f0422dd138389404244` |
| Message | `Implement and validate Milestone 3 execution strategies` |
| Frozen N | **480** |
| Frozen dataset SHA-256 | `a1cbe6ca11473f7479d2a5af40435834435960c87dd5045be1aad6788f156e35` |

Authority hierarchy:

1. **Approved research decisions** — [RESEARCH_PROTOCOL.md](RESEARCH_PROTOCOL.md) + [M7_RD_CLOSURE.md](M7_RD_CLOSURE.md).
2. **Implemented capabilities** — verified against current source under `src/`.
3. **Gate / implementation status** — this plan (§L / §M).
4. **Empirical artifacts** — still required for G4/G5/G6/G8; absence must not be papered over.

If this plan and the protocol conflict, the protocol wins.

---

## A. Executive summary

### M7 objective

Execute the **official** five-repetition × eight-scenario performance campaign on the frozen N=480 workload, under the approved session configuration and measurement boundary, with deferred numerical agreement against a B1 reference under a **frozen** common `atol`/`rtol` policy, then derive paired Speedup and summaries from **immutable Raw records plus separate deferred validation records** (never by editing Raw rows).

### What M1 / M2 / M3 already provide

| Milestone | Delivered (relevant to M7) |
|---|---|
| **M1** | Model acquisition checks; approved ORT CPU session factory; functional batch-1/8 shape/finite checks (not official timing). |
| **M2** | Deterministic generator; Pilot-256; WP3 duration estimation; **frozen N=480** and dataset identity SHA. |
| **M3** | Official strategy executors S1 / C2/C4/C8 / B1/B8/B16/B32; B1 facade → `BatchStrategyExecutor(batchSize:1)`; timing-boundary remediation; Concurrent drain; environment gate for WP3/pilot; correctness *primitives* (pool, comparer, reference store, Speedup aggregator). |

### What remains

- Enforceable session integrity for the official runner (M3 residual F-M4).
- Explicit frozen-dataset identity gate in the official path (M3 residual F-M5).
- **Researcher-approved** calibration procedure → freeze `atol`/`rtol` into the protocol record.
- On-disk B1 reference for N=480.
- Cross-strategy deferred validation under the frozen policy.
- Official five-repetition hybrid runner + raw/processed persistence + campaign authorization gates.
- Analysis/reporting pipeline that never mixes WP3 `T256`/`T1`/`T2` into official tables.

### Why M7 must be gated

Protocol: no official benchmark tables without a frozen tolerance policy; raw-score agreement vs B1 is required for summary-eligible Speedup. Executors alone do not constitute an official campaign.

---

## B. Baseline and implementation inventory

| Capability | Location | Status | M7 requirement | Evidence / verification |
|---|---|---|---|---|
| Approved model/session factory | `Model/ModelContract.cs` `CreateApprovedSessionOptions` | Implemented | Must be sole creation path for official Session | Code: `ORT_SEQUENTIAL`, intra/inter=1, `ORT_ENABLE_ALL`, CPU EP |
| Dataset load + SHA of file bytes | `Model/FlatFloat32Dataset.cs` `Load` | Implemented | Load frozen N=480 file only | Load computes SHA-256 of on-disk bytes |
| In-memory fixture flag | `FlatFloat32Dataset.CreateInMemory` / `IsInMemoryTestFixture` | Implemented (tests) | Reject for official runs | `ExecutorPreconditions.RequireOnDiskDatasetIdentity` |
| On-disk identity gate helper | `Inference/ExecutorPreconditions.cs` | Helper present; **not wired into official runner** (runner absent) | Runner must call + bind expected frozen SHA/N/length/metadata | Unit test only today |
| Frozen N=480 identity | Meta + WP3 evidence | Frozen | Normative SHA `a1cbe6ca…156e35`; N=480; length 289013760 | Committed meta + WP3 docs/evidence |
| Output buffers / Option C pool | `Measurement/ValidationBufferPool.cs` | Implemented | R×8 allocate + NaN pre-touch **outside** timing | Tests in `BufferPoolAndSpeedupTests` |
| Official buffer completeness | `OfficialBufferSlot` | Implemented | `Complete` / `PartialOrFailed` terminal | Same |
| S1 executor | `Inference/SequentialOfficialExecutor.cs` | Implemented (M3) | Official baseline timed path | Distinct from WP3 `SequentialDurationExecutor` |
| Concurrent executor | `Inference/ConcurrentExecutor.cs` | Implemented (M3) | C2/C4/C8; drain after cancel/fault | M3 tests |
| Batch executor | `Inference/BatchStrategyExecutor.cs` | Implemented (M3) | B1/B8/B16/B32 | M3 tests |
| Scenario dispatch / warm-up | `Inference/ScenarioExecutor.cs` | Implemented | Same-strategy warm-up helper | M3 |
| B1 facade | `Inference/BatchSizeOneExecutor.cs` | Facade → BatchStrategy B1 | Reference/repeatability CLI only | `Program.cs` create/check-repeatability |
| B1 reference store | `Validation/OutputReferenceStore.cs` | Implemented | Create/load/verify for N=480; explicit only | CLI modes; **no N=480 reference artifact yet** |
| `OutputCopyGuard` | `Validation/OutputCopyGuard.cs` | Implemented | Inside timed Execute | Used by all official executors |
| Deferred comparer | `Validation/OutputComparer.cs` + `DeferredValidationRunner.cs` | Implemented | Outside timing; PendingCalibration not summary-eligible | Tests |
| Tolerance policy | `Validation/TolerancePolicy.cs` | Pending default; freeze API exists | Frozen policy before official campaign | No production freeze file |
| Calibration helpers | `Calibration/ToleranceCalibrationSupport.cs` | Helpers only; **no selection algorithm** | Support approved procedure; never fit official timings | Explicit code comments |
| Paired Speedup gating | `Measurement/PairedSpeedupAggregator.cs` | Implemented | Post-repetition, correctness-gated | Tests |
| Environment gate | `Measurement/PilotEnvironmentGate.cs` + `PowerModeSatisfaction.cs` | Implemented (WP3) | Reuse for official AC + Best Performance hard-fail | Effective overlay GUID path |
| Timing boundary (executors) | M3 executors | Validated for M3 | Preserve; runner must not move gates into timer | Phase-log tests; audit |
| Scenario orchestration (5×8) | — | **Missing** | Official runner | OUTPUT_CORRECTNESS hybrid loop deferred |
| Raw + deferred validation persistence | `results/raw/` + processed validation planned | **Missing** runner writer | Immutable Raw at finish; separate deferred validation records; join for summaries | Protocol L166–169; §I dual-record model |
| WP3 duration isolation | Types + docs | Documented | Hard exclude T256/T1/T2 from official aggregation | WP3_N_SELECTION disclaimer |

---

## C. M7 dependency graph and execution order

### Chronological artifact-production order (proposed practical plan)

With RD-1 / RD-4 closed, the **chronological artifact-production order** is:

```text
G0 Repo/artifact integrity
  → G1 Approved Session integrity (factory/wrapper available)
  → G2 Frozen dataset identity (N=480 + SHA)
  → G3 Environment (AC + Best Performance)
  → Produce B1 reference artifact (BatchStrategy B1 on frozen dataset)
  → Calibration observations (no official campaign timings)
  → Researcher approval → freeze atol/rtol (G4 evidence)
  → G6 Cross-strategy numerical validation (frozen policy + B1)
  → G7 Runner dry-run / structural verification
  → G8 Researcher authorization → official 40-run campaign
  → Analysis (Raw + deferred validation → derived; never edit Raw)
```

This chronological order is now the **approved** scheduling (RD-1, RD-4). Empirical steps (B1 create, calibration observations, freeze, confirmation) still require separate execution authorization.

### Official-runner gate preconditions (what G4 / G5 mean at campaign start)

Distinguish **when artifacts are produced** from **what the official runner checks** before any official timed Execute:

| Gate | Runner precondition at official campaign start | Chronological production note |
|---|---|---|
| **G5** | Verified on-disk B1 reference for frozen N=480 loads successfully | Produced **before** calibration observations in the proposed practical order (above) |
| **G4** | Frozen non-pending `atol`/`rtol` policy is loaded | Freeze occurs **after** calibration observations and researcher approval |
| **G4 and G5 together** | Both must pass before G7/G8 official timing | Runner does not re-run calibration or regenerate B1; it only verifies artifacts exist and match identity |

So: chronologically, B1 generation precedes calibration observations in this plan; at runner preflight, **G4** and **G5** are both **load/verify** gates (policy frozen + reference intact), not a statement that calibration happens after the campaign starts.

### Calibration vs B1 reference (inspection-based)

**What exists today**

- `ToleranceCalibrationSupport.ObserveAgainstReference(candidate, reference, …)` compares a candidate buffer to a reference buffer using a **probe** policy (`atol=0`, `rtol=0`) only to **measure** `MaxAbsDiff` / `MaxRelDiff` — it does **not** choose production tolerances ([ToleranceCalibrationSupport.cs](../src/ParallelInferenceResearch/Calibration/ToleranceCalibrationSupport.cs)).
- Protocol requires calibration on the **same hardware/.NET/ORT** as official runs; forbids fitting tolerances to **official** benchmark results; leaves **values and exact procedure open** ([RESEARCH_PROTOCOL.md](RESEARCH_PROTOCOL.md) § Correctness and tolerance).
- B1 is the Output Correctness Reference; reference store is content-addressed and explicit-create only.

**Approved implication (RD-1, RD-4):** calibration observations use candidate logits vs the authoritative B1 reference on the frozen N=480 calibration partition; B1 artifact production precedes those observations. Confirmation uses samples 96–479 only.

No official timing results may enter tolerance selection.

---

## D. Session configuration integrity (addresses M3 F-M4)

### Current limitation (verified)

Today’s M3 executors take `(InferenceSession session, SessionOptions sessionOptions)` as **separate** parameters and validate **only** the options object via `ExecutorPreconditions.ValidateApprovedSessionOptions` (e.g. `SequentialOfficialExecutor`, `ConcurrentExecutor`, `BatchStrategyExecutor`). That dual-parameter surface is what allows a caller, in principle, to pass a Session created with one options instance and a different options object for validation.

Production CLI currently pairs them by convention: `using var sessionOptions = ModelContract.CreateApprovedSessionOptions();` then `using var session = new InferenceSession(..., sessionOptions);` and passes **that same** `sessionOptions` into facade/executor calls (`Program.cs` reference paths). Both types are disposed at the end of the same `using` scopes in those paths.

### Proposed M7 engineering design (minimal, not implemented)

**Contract for sealed `ApprovedInferenceSession` (name illustrative):**

1. **Sole factory creation.** Only an approved static factory may create the wrapper. There is **no** public constructor that accepts an arbitrary `InferenceSession` together with unrelated `SessionOptions`.
2. **Factory sequence and where validation occurs.** The factory (a) creates `SessionOptions` via `ModelContract.CreateApprovedSessionOptions()`, (b) runs `ValidateApprovedSessionOptions` **once at creation**, (c) constructs `new InferenceSession(modelPath, options)` with **those** options, (d) stores an **immutable configuration snapshot** for audit/provenance (execution mode, intra/inter-op threads, graph optimization level, EP identity string, approved configuration text), (e) returns the wrapper. Official executors/runners must **not** accept a free-floating `SessionOptions` argument for re-pairing.
3. **Official entrypoints / mismatch resolution.** Official M7 entrypoints (runner and official scenario Execute path) accept **only** `ApprovedInferenceSession`. They do **not** accept separate raw `InferenceSession` + `SessionOptions`. To bridge today’s dual-parameter executors without preserving the pairing hazard, M7 must either (i) change official executor signatures to take the wrapper only, or (ii) provide a **private** unwrap usable solely from the wrapper type (e.g. internal accessors) so call sites cannot supply a foreign Session with a different options object. Public dual-parameter official APIs are not retained for the official path.
4. **Ownership and disposal (based on this repository’s ORT C# usage, not native introspection).** In `Microsoft.ML.OnnxRuntime` as used here, both `SessionOptions` and `InferenceSession` implement `IDisposable`. Existing production code creates both with `using` and disposes both in the same scope (`Program.cs`). The proposed wrapper therefore **owns both** the `InferenceSession` and the `SessionOptions` instance used to construct it, and disposes **each exactly once** when the wrapper is disposed (same ownership pattern as current CLI scopes). Callers must not dispose the inner session or options independently. This does **not** assert undocumented ORT internal lifetime rules beyond that pattern.
5. **Unchanged research settings.** Exact approved ORT configuration remains: `ORT_SEQUENTIAL`, intra-op = 1, inter-op = 1, `ORT_ENABLE_ALL`, CPU EP.
6. **Tests (when implemented).** Cannot construct the wrapper with non-approved options; official APIs reject raw Session/options pairs; disposal is single-owner.

**Separate clearly**

- **ORT API limitation (unchanged):** this design does **not** claim that native Session settings can be independently inspected after construction. Approval is enforced at factory creation time via the options object and the inseparable wrapper boundary.
- **Application-level guarantee:** at the M7 official boundary, a caller cannot pair an arbitrary Session with an unrelated “approved” options object.

This remains an **engineering proposal only**. It is **not** implementation authorization and does not change research session settings.

---

## E. Dataset identity gate (addresses M3 F-M5)

### Normative frozen identity (verified against committed meta + WP3 record)

| Field | Required value |
|---|---|
| N | 480 |
| Binary | `results/datasets/dataset-n480-seed20261127-pcg32.bin` (Git-ignored) |
| Sidecar | `dataset-n480-seed20261127-pcg32.meta.json` |
| SHA-256 | `a1cbe6ca11473f7479d2a5af40435834435960c87dd5045be1aad6788f156e35` |
| ExpectedByteLength | 289013760 |
| DataSeed | 20261127 |
| InitSequence | 54 |
| PRNG | PCG-XSH-RR-32 (approved multiplier / mapping as in meta) |

### M7 preconditions (fail closed)

1. Dataset path on disk; `IsInMemoryTestFixture == false`.  
2. `RequireOnDiskDatasetIdentity` **plus** compare SHA to the normative frozen hash above.  
3. `SampleCount == 480`.  
4. Sidecar metadata matches generator specification (seed, sequence, algorithm, mapping, dimensions, byte length).  
5. Recomputed file SHA matches sidecar and normative hash.  
6. Any mismatch → abort before preparation/timing.

**Do not regenerate** the dataset in M7.  
**Runner must call** the gate explicitly (helper alone is insufficient).

---

## F. Calibration and tolerance freeze

### Objective

Produce a single common frozen `(atol, rtol)` policy for `|x − r| ≤ atol + rtol · |r|` applied identically to all eight scenarios’ deferred comparisons vs the B1 reference, on the official machine/.NET/ORT stack.

### What is already specified (protocol / code)

| Topic | Specified? | Source |
|---|---|---|
| Formula | Yes | Protocol / OUTPUT_CORRECTNESS |
| Same HW/.NET/ORT as official | Yes | Protocol |
| Do not fit to official benchmark results | Yes | Protocol |
| Do not invent by multiplying scenario errors | Yes | Protocol |
| Bitwise / Argmax = diagnostics only | Yes | Protocol |
| `PendingCalibration` not summary-eligible | Yes | Comparer / ValidationReport |
| Helper to *observe* diffs vs a reference buffer | Yes | `ObserveAgainstReference` |
| Freeze record formatting | Yes | `FormatFrozenRecord` / pending record |
| Exact calibration dataset / partitions | **Yes (RD-1)** | Frozen N=480; calib 0–95; confirm 96–479; all eight scenarios vs B1 |
| Near-zero handling beyond formula | **Yes (RD-3)** — formula only; rel-diff may be undefined | Closed |
| Acceptance / candidate reporting | **Yes (RD-2)** — transparent candidates; no silent freeze; confirmation independent | Closed |
| Numeric `atol`/`rtol` values | **No** — must not invent; G4 needs approved freeze file | Empirical pending |

### Proposed workflow skeleton (pending researcher fill-in of §N)

1. Pass G1–G3.  
2. Ensure authoritative B1 reference exists for frozen dataset (or approved alternate calibration reference).  
3. Collect calibration observations **outside** any official campaign Stopwatch (e.g. B1 repeatability and/or other approved cases) via existing helpers + evidence notes.  
4. Researcher selects and **approves** one `(atol, rtol)` + `policyId`.  
5. Persist freeze evidence; update protocol/open-item closure **by researcher authorization**.  
6. Load frozen `TolerancePolicy` in official runner; never `Pending` for summary-eligible Speedup.

### Transition

`TolerancePolicy.Pending` → `TolerancePolicy.CreateFrozen(policyId, atol, rtol)` only after approval. Official runner refuses campaign start if policy is pending.

### Prohibitions

- No official 40-run timings as calibration inputs.  
- No WP3 T256/T1/T2 as calibration inputs.  
- No undocumented threshold invention in code.

---

## G. B1 reference generation

### Specified / implemented

| Topic | Status |
|---|---|
| Authoritative path | `BatchStrategyExecutor` batch size 1 via `BatchSizeOneExecutor` facade |
| Explicit create/regenerate CLI | `--create-reference` / `--regenerate-reference` |
| Content-addressed binary + manifest + lock | `OutputReferenceStore` |
| Identity expectations | Model/dataset SHA, N, output width, ORT/.NET, session config string, output name |
| Fail closed on incomplete/corrupt store | Implemented |
| Layout | Flat `N × OutputWidth` float32 logits, sample-major |

### M7 requirements

- Generate from **frozen N=480** file only (after G2).  
- Use approved Session factory/wrapper (G1).  
- Untimed; not a benchmark.  
- Persist under `results/processed/` (or approved dir); record binary SHA in run manifest.  
- Load via `LoadVerified` before deferred validation; release lock before timed work (already designed).

### Open (§N)

- Whether regenerate is allowed after freeze of tolerances / mid-study.  
- Retention/naming policy relative to multiple machines (single-machine study assumed unless expanded).

**Do not generate the reference in this planning task.**

---

## H. Cross-strategy numerical validation

### Scope

After frozen policy + B1 reference:

| Scenario | Compare to |
|---|---|
| S1, C2, C4, C8, B1, B8, B16, B32 | B1 reference store logits |

- Raw scores only; **no Softmax**.  
- Element-wise formula with common frozen `atol`/`rtol`.  
- Sample-wise diagnostics (first failing samples, argmax mismatches) as today.  
- NaN/Inf → structural fail.  
- `PartialOrFailed` / incomplete → structural fail; never summary-eligible.  
- `PendingCalibration` → not Valid / not summary-eligible.  

### Placement

**Outside** timed Execute only (`DeferredValidationRunner` / post-scenario).

### Open (§N)

- Whether G6 must fully pass on all strategies before G8, or hybrid campaign allows per-rep exclusions via existing Speedup gating (protocol supports paired gating with exclusions; full pre-campaign gate is an engineering/policy choice for readiness).

---

## I. Official Benchmark Runner design (not implemented)

### Suggested CLI (engineering proposal)

```text
dotnet run --project src/ParallelInferenceResearch -- --official-run \
  --model <path> \
  --dataset <frozen-n480.bin> \
  --dataset-meta <sidecar.json> \
  --expected-dataset-sha a1cbe6ca11473f7479d2a5af40435834435960c87dd5045be1aad6788f156e35 \
  --reference-dir results/processed \
  --tolerance-policy <frozen-policy.json> \
  --out-raw results/raw/<run-id>/ \
  --out-processed results/processed/<run-id>/ \
  --run-id <id>
```

Separate modes (already exist / remain separate): `--create-reference`, `--estimate-n`, calibration tooling — **must not** share the official timed loop.

### Preflight (before any timed Execute)

1. G0–G3, G4 (frozen policy file), G5 (reference load).  
2. Optional G6 pre-check or rely on per-rep deferred validation (see §N).  
3. Approved Session wrapper creation.  
4. Dataset identity gate.  
5. Environment `CaptureAndRequire`.  
6. Allocate Option C pool for `5 × 8` slots; NaN pre-touch.  
7. **One** untimed Sequential preparation **60 s** before the official repetitions (protocol).  
8. Per scenario: same-strategy untimed warm-up into **throwaway** buffers; then timed Execute into official slot.

### Matrix and scenario-order provenance

- Repetitions `r = 0..4` (five).  
- Scenarios: all eight.  
- **Order (approved):** randomized **independently inside each repetition**; seed `20261127 + repetition`. Do not change this seed formula or introduce a different randomization policy.
- Total: **40** official timed scenario executions.

**Repetition manifest durability (required):**

For each repetition, **before the first timed scenario of that repetition starts**, durably persist a **repetition manifest** that includes at least:

- `runId`, `repetition`  
- `scenarioOrderSeed` (`20261127 + repetition`)  
- shuffle algorithm name and PRNG implementation/version  
- the **actual ordered list** of the eight scenario IDs for that repetition  
- a stable manifest identifier and/or content integrity check (e.g. manifest id + hash)

Each Raw scenario record for that repetition must reference **that exact** persisted manifest via a stable identifier or integrity-checked reference (not a mutable in-memory-only list). If the repetition manifest cannot be durably persisted, do **not** start timed scenarios for that repetition (fail closed for that repetition/campaign start as appropriate).

### Timing placement

- Start/stop Stopwatch **only** inside strategy `Execute(..., timeIt: true)` as already implemented.  
- Runner must not wrap prep/warm-up/validation/IO/persistence in that Stopwatch.  
- Concurrent: Task scheduling + WaitAll (+ drain) remain inside executor timing.

### Failure / cancellation (align with OUTPUT_CORRECTNESS hybrid policy)

| Class | Behavior |
|---|---|
| Global infra (dataset, reference, pool budget, env, policy pending) | Abort study; no partial “official complete” claim |
| Scenario-local Execute failure | Mark slot `PartialOrFailed`; write an immutable Raw record only when the rules below allow a durable observation; continue other scenarios in the repetition under hybrid policy |
| Study-level Aborted | When required by hybrid rules, including **Raw persistence failure** (below) |
| Cancellation | Drain Concurrent workers before return (M3); do not Complete slot |

Exact hybrid edge cases remain as in OUTPUT_CORRECTNESS; runner must implement that policy, not reinvent it. Process-level resume/retry after crash remains **RD-6** (open).

#### Execution outcome vs timing outcome

Keep these distinct:

- **Execution outcome:** whether the strategy attempt completed successfully, failed, or was cancelled (and buffer completeness).  
- **Timing outcome:** whether a **usable elapsed** value was observed from the official Stopwatch for that attempt.  

A persisted record **without** a usable `elapsedMs` is never a valid **performance** observation for Speedup/throughput. Invented elapsed values are forbidden. **RD-6** (resume/retry) remains open; no resume mechanism is defined here.

#### Failure phases → what may be written (no invented elapsed)

| Phase | Execution / timing outcome | Persist Raw **timing** record? | Other durable record? |
|---|---|---|---|
| Failure **before** Stopwatch starts (incl. prep/warm-up/gates after campaign start but before that scenario’s timer) | Failed or aborted attempt; **no** usable elapsed | **No** Raw timing record | Optional study/attempt diagnostic log (non-performance); not used as official timing |
| Failure **after** timing started but **before** a usable elapsed is available | Execution failed/incomplete; **no** usable elapsed | **No** Raw timing record | Slot `PartialOrFailed` as applicable; optional diagnostic/attempt log only |
| Failure **after** usable elapsed observed, **before** durable Raw persistence succeeds | Execution may be success or fail; timing observed **in memory only** | Raw timing record **required** for an official recorded result; if persistence fails → **not** a recorded official result (below) | Do not treat in-memory elapsed as archived |
| Failure **while persisting** the Raw record | Same as persistence failure | No successful Raw timing archive for that attempt | Fail closed (below); do not patch partial files with invented fields |

**Summary:** Raw **timing** records are written only when a usable elapsed has been observed **and** the atomic Raw write succeeds. Attempts without usable elapsed may leave diagnostics only; they never count as official performance rows.

#### Raw persistence failure (fail closed)

Applies when a usable elapsed was observed but the immutable Raw timing record could not be durably committed:

- That attempt must **not** be treated as a successfully recorded official result.  
- The runner must **not** continue as though the record were safely stored.  
- Study-level behavior: **fail closed** (abort further official scenario starts for this campaign/run; mark study incomplete/aborted as appropriate).  
- **Preserve** any Raw records already written successfully; they remain immutable and unchanged.  
- Do **not** overwrite, mutate, or “repair” earlier Raw records to recover.  
- Do **not** invent elapsed values or introduce a resume mechanism here; **RD-6** remains open.

### Dual-record persistence model (resolves Raw immutability vs deferred validation)

Raw timing and deferred correctness are **two logically independent, append-only artifact families**. They must not be merged into one mutable row.

#### A. Immutable Raw scenario record (official timing archive)

Write **atomically** (temp + rename) **immediately after** a timed scenario attempt that produced a **usable elapsed**, once that elapsed is known and ready to archive.

Include **only** information known at that point, for example:

- `runId`, `gitHead`, `repetition`, `scenarioId`  
- `scenarioOrderSeed`  
- stable reference to the **already-persisted** repetition manifest (id and/or integrity hash) that holds the ordered scenario list  
- `elapsedMs` (**required** on Raw timing records — usable observed value only; never invent)  
- execution-outcome fields available at finish (e.g. success vs failed-after-elapsed, `bufferCompleteness`)  
- `datasetSha256`, `modelSha256`  
- `ortVersion`, `dotnetVersion`, `sessionConfiguration` (from the approved wrapper snapshot)  
- environment and GC/working-set diagnostics around the timed call, as applicable  
- `isOfficial=true`

**Do not** include `validationStatus` or other deferred-comparison fields that are not yet known.

Once written, Raw records must **never** be modified. A Raw timing record without usable `elapsedMs` must not exist; diagnostics without elapsed are not Raw timing records.

#### B. Deferred validation record

After numerical comparison (always **outside** timed Execute), write a **separate** validation result record, also append-only / immutable once finalized.

Link to the corresponding Raw record with stable identifiers, at minimum:

`runId` + `repetition` + `scenarioId`

Include validation status, comparison summary, failure details, and relevant `policyId` / B1 reference identity (e.g. reference binary SHA).

#### Derived summaries

Derived Speedup tables and summaries under `results/processed/` must be generated from **Raw records joined with their corresponding validation records**. They must never rewrite Raw files. WP3 duration artifacts remain excluded.

### Isolation from WP3

- Official runner refuses to read WP3 evidence JSON as timing input.  
- Separate output directories / `isOfficial` flag.  
- No code path that aggregates `T256`/`T1`/`T2` into Speedup.

---

## J. Official campaign protocol

### Approved (protocol)

| Item | Rule |
|---|---|
| Size | 5 repetitions × 8 scenarios = 40 timed Executes |
| Scenario order | Randomized **independently inside each repetition**; seed `20261127 + repetition` (do not change) |
| Order provenance | Persist repetition manifest **before** the first timed scenario of that repetition: seed, shuffle algorithm/PRNG identity, actual ordered list of eight scenario IDs; Raw records reference that manifest by stable id/integrity check |
| Prep | 60 s untimed **Sequential** before official repetitions |
| Warm-up | Same strategy, untimed, before each timed call |
| Environment | AC power; Windows Best Performance; record power source; operator records mode |
| Affinity | None; no turbo forcing; no core-placement claims for C8 |
| Raw records | Atomic write only after usable elapsed is observed and write succeeds; no Raw timing row without elapsed; immutable thereafter |
| Validation records | Separate deferred records linked by `runId`+`repetition`+`scenarioId`; immutable once finalized |
| Raw persistence failure | Fail closed at study level; preserve already-written Raw records; do not mutate them |

### Thermal / environment wording until RD-7 is closed

**RD-7 remains open.** Until quantitative thermal thresholds are researcher-approved:

- Record the available environment and power information (AC status, Best Performance / effective overlay evidence, operator notes as applicable).  
- Do **not** claim that the campaign has quantitative thermal-throttling protection.  
- Do **not** invent temperature, clock, or throttling thresholds.  
- Do **not** silently invalidate runs using an undocumented thermal rule.

### Open / not fully specified (§N)

- Quantitative thermal throttling thresholds (**RD-7**).  
- Whether a single scenario failure invalidates the whole repetition vs hybrid continue (related to hybrid policy / readiness).  
- Resume/retry after process crash or Raw persistence abort (**RD-6**).  
- Multi-day campaign splitting.

### Invalidation (minimum fail-closed set from existing rules)

- Not on AC / not Best Performance at preflight.  
- Dataset/reference/policy identity failure.  
- Pending calibration at campaign start.  
- Mixing non-official timings into official tables.  
- Failure to durably persist a required Raw record (study-level abort; earlier Raw files preserved).

---

## K. Analysis and reporting

| Output | Rule |
|---|---|
| Raw per-run | Immutable Raw **timing** records only (usable `elapsedMs` required; config, diagnostics, completeness) — never edited for validation; attempts without elapsed are diagnostics only |
| Validation per-run | Separate deferred validation records linked by `runId`+`repetition`+`scenarioId` |
| Throughput | `N / elapsedSeconds` (N=480), not batch/call count; only for Raw rows with usable elapsed |
| Paired Speedup | `elapsed(S1,r) / elapsed(X,r)` only if both Raw rows exist with usable elapsed **and** both corresponding validation records are summary-eligible |
| Exclusions | By `PairedSpeedupAggregator` reasons; Raw and validation records retained |
| Tables/figures | Later under `results/figures/`; no fabricated values |
| Provenance | Git HEAD, SHAs, policyId, env, order seeds, shuffle algorithm/PRNG identity, per-repetition ordered scenario lists |

No performance superiority claims in planning docs.

---

## L. Gate matrix

| Gate | Preconditions | Evidence | Pass condition | Failure action | Impl. status |
|---|---|---|---|---|---|
| **G0** Repo/artifact integrity | Clean understanding of HEAD; no accidental WP3 rerun in official inputs | `git rev-parse`, file inventory | Expected M3+ baseline; rerun JSON ignored | Stop | Manual |
| **G1** Model/runtime/session | Approved factory/wrapper | Session options checks; model SHA | Exact approved ORT config | Abort | Partial (factory yes; wrapper no) |
| **G2** Dataset identity | On-disk N=480 + meta | SHA `a1cbe6ca…`, length, meta fields | Full match | Abort | Partial (helper; not runner-wired) |
| **G3** Environment | AC + Best Performance | `PilotEnvironmentGate` | Hard-fail pass | Abort | Implemented (reuse) |
| **G4** Calibration freeze | Researcher-approved numeric freeze after calibration observations (RD-1/RD-2) | Frozen policy file + approval evidence | Non-pending policy **loaded/verified** at runner preflight | Block campaign | Infra yes; **values/evidence absent** |
| **G5** B1 reference | Frozen dataset; BatchStrategy B1 artifact (RD-4) | Store load verify | Identity match at runner preflight | Abort | Infra yes; artifact **absent** |
| **G6** Cross-strategy correctness | G4+G5; confirmation partition; all eight must pass (RD-5) | Confirmation reports | All eight summary-eligible | Block G8 | Infra yes; **not run** |
| **G7** Runner dry-run | Structural gates + manifests + persistence paths | Dry-run logs / readiness JSON | No official timed Execute; structural OK | Fix runner | **Software done** (empirical G4–G6 still block readiness) |
| **G8** Campaign authorization | Researcher sign-off after G4–G7 | Written approval | Explicit authorize | Do not run | **Not authorized** |

---

## M. Implementation work packages

**Software status:** WP-M7-1…7 implemented for infrastructure/tests/dry-run. **Not authorized:** empirical B1 create, calibration observation runs, numeric freeze, G8 campaign.

### WP-M7-1 — Session integrity — **software done**
- **Scope:** `ApprovedInferenceSession` (or equivalent) factory; runner-only API.  
- **Depends on:** none beyond M3.  
- **Likely files:** new type under `Inference/` or `Model/`; `ScenarioExecutor` / runner entry; tests.  
- **Tests:** cannot pair mismatched Session/options; approved config only.  
- **Accept:** F-M4 closed for official path.  
- **Non-goals:** changing ORT settings.

### WP-M7-2 — Dataset identity enforcement — **software done**
- **Scope:** extend gate to normative SHA/N/meta; call from runner.  
- **Depends on:** WP-M7-1 optional.  
- **Likely files:** `ExecutorPreconditions`; runner.  
- **Tests:** reject wrong SHA, N, in-memory, missing file.  
- **Accept:** F-M5 closed for official path.  
- **Non-goals:** regenerate dataset.

### WP-M7-3 — B1 reference workflow — **software done; G5 BLOCKED; empirical create NOT authorized**
- **Scope (software only):** implement explicit create/verify helpers for BatchStrategy B1 on frozen N=480.  
- **Depends on:** WP-M7-1/2, G3.  
- **Accept (software):** create and load/verify are distinct; refuse overwrite without regenerate flag; runner/preflight/dry-run **never** create or regenerate B1.  
- **G5 status:** **BLOCKED** until an on-disk N=480 B1 artifact exists and loads under identity checks.  
- **Authorization:** empirical B1 generation/regeneration requires a **separate explicit user authorization**. Software completion of WP-M7-3 does **not** authorize create/regenerate.  
- **Empirical:** N=480 B1 artifact not generated; no reference binary present.  
- **Non-goals:** timing; treating reference gen as benchmark; implying G5 is ready or complete.

### WP-M7-4 — Calibration infrastructure — **software done; observations not run**
- **Scope:** tooling + evidence pipeline for RD-1/RD-2; freeze document load/verify (G4).  
- **Depends on:** G2, G3; B1 artifact before observations (RD-4).  
- **Accept (software):** partitions, candidate reports, pending blocks campaign; no silent freeze.  
- **Empirical:** calibration observations and numeric freeze not executed.  
- **Non-goals:** inventing atol/rtol; using official campaign data.

### WP-M7-5 — Numerical validation / G6 — **software done; confirmation not run**
- **Scope:** deferred validate all strategies vs B1 under frozen policy; confirmation partition hard gate.  
- **Depends on:** G4 and G5 artifacts (frozen policy + B1 reference).  
- **Accept (software):** G6 gate logic; PendingCalibration not summary-eligible.  
- **Empirical:** confirmation under frozen policy not run.  
- **Non-goals:** Softmax; new metrics.

### WP-M7-6 — Official runner + Raw / validation persistence — **software done; campaign disabled**
- **Scope:** 5×8 loop; **persist repetition manifest before first timed scenario** of each repetition; Raw records reference that manifest; prep/warm-up; hybrid failures; **immutable Raw timing writers** (usable elapsed only); **separate deferred validation writers**; fail-closed Raw persistence abort; derived summaries from Raw∪validation joins.  
- **Depends on:** WP-M7-1..5 as required by gates.  
- **Accept (software):** dry-run path; official timed Execute blocked without G8.  
- **Non-goals:** publishing findings without G8; resume (RD-6 closed: no resume).

### WP-M7-7 — Dry-run and campaign readiness — **software done**
- **Scope:** end-to-end dry-run; checklist; G8 readiness report (does not authorize campaign).  
- **Depends on:** WP-M7-6.  
- **Accept (software):** `--m7-dry-run` exercises gates/manifests/persistence without official timed Execute.  
- **Non-goals:** silent start of official campaign; claiming G4–G6/G8 complete without evidence.

---

## N. Research decisions (RD-1 … RD-9) — CLOSED

Full text: [M7_RD_CLOSURE.md](M7_RD_CLOSURE.md). Summaries:

| ID | Status | Closed decision (short) | Empirical still required |
|---|---|---|---|
| **RD-1** | **Closed** | Frozen N=480; B1 reference; calib 0–95 / confirm 96–479; all eight scenarios; outside timed Execute | Run calibration observations when authorized |
| **RD-2** | **Closed** | Common pair; formula unchanged; transparent candidates; no silent freeze; confirmation independent; G4 needs approved freeze file | Numeric pair + approval evidence |
| **RD-3** | **Closed** | Formula only; no near-zero special cases | — |
| **RD-4** | **Closed** | B1 before calibration; runner load/verify only | Create N=480 B1 artifact when authorized |
| **RD-5** | **Closed** | G6 hard gate; all eight must pass confirmation | Confirmation evidence under frozen policy |
| **RD-6** | **Closed** | No resume; new `runId` + full 5×8; preserve Raw | — |
| **RD-7** | **Closed** | AC + Best Performance hard; no invented thermal thresholds | Operator notes as applicable |
| **RD-8** | **Closed** | B1 immutable after G4/campaign start for that study | — |
| **RD-9** | **Closed** | Protocol normative; separate immutable evidence artifacts; never claim approval without evidence | Frozen policy document when approved |

**Already decided (do not reopen without protocol change):** eight scenarios; S1/B1 roles; N=480; session threads/mode; 5 reps; per-rep scenario shuffle seed `20261127+repetition`; 60 s Sequential prep; same-strategy warm-up; measurement includes/excludes; C8 = request-level workers only.

---

## O. Explicit non-goals

- No model, ORT version, EP, or session thread/mode change.  
- No scenario add/remove/redefinition.  
- No N change; no dataset regeneration.  
- No invented tolerances or performance claims.  
- No official 5×8 campaign, calibration observation execution, or B1 N=480 generation without separate authorization.  
- No Push unless separately authorized.  
- No staging/commit of `results/processed/wp3-n-selection-evidence-rerun.json`.  
- No treating WP3 duration estimates as official S1 or Speedup inputs.  
- This document does **not** authorize G8, does **not** authorize empirical B1 generation (G5 remains blocked without a separate explicit user authorization), and does **not** claim G4/G5/G6 complete.

---

## Document control

| Field | Value |
|---|---|
| Drafted against HEAD | `636fab596b382b934dfe7f0422dd138389404244` |
| Companion records | [MILESTONE3_CONCURRENT_BATCH.md](MILESTONE3_CONCURRENT_BATCH.md), [WP3_N_SELECTION.md](WP3_N_SELECTION.md), [OUTPUT_CORRECTNESS.md](OUTPUT_CORRECTNESS.md), [RESEARCH_PROTOCOL.md](RESEARCH_PROTOCOL.md) |
| Remediation / implementation note | RD-1–RD-9 closed by researcher authorization. WP-M7-1…7 software + tests + `--m7-dry-run` implemented. G4/G5/G6/G8 empirical artifacts and official campaign remain unauthorized/incomplete. G5 stays BLOCKED; B1 generation is not authorized by this document or by prior software-implementation authorization. |
| Next step | **Requires new explicit user authorization before any empirical step.** Candidate sequence only after that authorization: B1 N=480 create (to unblock G5) → calibration observations → numeric freeze (G4) → confirmation (G6) → G8 campaign. Do not treat “next step” wording as authorization. |
