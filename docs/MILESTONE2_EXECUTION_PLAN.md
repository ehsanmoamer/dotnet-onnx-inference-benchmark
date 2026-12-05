# Milestone 2 Execution Plan — Final Draft for Researcher Review

**Status:** Planning / documentation only. **Not** authorization to implement or execute Milestone 2.  
**Repository baseline:** `main` @ `2816695` (*Implement output correctness validation infrastructure*).  
**Document type:** Final execution plan incorporating researcher-approved decisions.

This document does **not** authorize:

- Source implementation of Milestone 2
- Dataset generation (including Pilot-256)
- B1 reference generation
- Tolerance calibration
- Pilot timing or any benchmark execution
- Git commit or push

---

## Classification legend

| Label | Meaning |
|---|---|
| **Approved — explicit researcher decision** | Settled by the researcher; must be followed in future implementation |
| **Approved research design** | Already fixed in the research protocol / overview; unchanged |
| **Existing capability** | Present in the repository at `2816695`; reuse; do not redesign |
| **Proposed engineering recommendation** | Implementation packaging detail; does not change research decisions |
| **Open implementation detail** | Remaining non-research item, if any |

---

## 1. Purpose and research context

Milestone 2 prepares the **fixed, reproducible input workload** and a **limited Sequential duration-estimation path** so that final sample count `N` can be selected under the approved protocol. It does **not** answer the research questions and does **not** produce official performance findings.

### 1.1 Approved research design (unchanged)

- Eight scenarios: `S1`, `C2`, `C4`, `C8`, `B1`, `B8`, `B16`, `B32`
- Model: ONNX Model Zoo ResNet-18 v1 (`resnet18-v1-7.onnx`)
- ONNX Runtime CPU EP, package version **1.32.0**
- Input `float32[N, 3, 224, 224]` (`data`); output `float32[N, 1000]` (`resnetv15_dense0_fwd`); **no Softmax**
- Session: `ORT_SEQUENTIAL`, intra-op 1, inter-op 1, `ORT_ENABLE_ALL`
- Data seed `20261127` (inputs only; not an experimental factor); scenario-order seeds separate
- Allowed `N`: multiples of 32 in `[256, 1024]`
- Five official repetitions (after frozen `N` and frozen tolerance)
- **S1** = official Performance Speedup baseline
- **B1** = Output Correctness Reference
- Full correctness validation **outside** timed measurements
- **C8** = eight request-level workers (no core-placement claims)
- Final official dataset identical across all official scenarios
- `atol` / `rtol` independently calibrated and frozen before official benchmarking (values still open)

### 1.2 Milestone boundaries (approved clarification)

| Milestone | Role |
|---|---|
| **M2** | Deterministic dataset infrastructure, Pilot-256, limited Sequential duration estimation (`T256` / `T1` / `T2`), and N-selection |
| **M3** | Concurrent and Batch strategy implementation |
| **M7** | Official benchmark execution and analysis |

The M2 Sequential duration-estimation path is **not** the full official S1–B32 timed study runner.

`T256`, `T1`, and `T2`:

- are duration-estimation measurements for dataset-size selection only;
- are **not** official S1 benchmark repetitions;
- must **not** be reported as official performance findings;
- must **not** enter paired Speedup aggregation.

**S1** remains the official Performance Speedup baseline for the official campaign (M7).

### 1.3 Existing capabilities (do not redesign)

At commit `2816695`:

- `FlatFloat32Dataset` loads an existing float32 NCHW file and records file SHA-256 (does **not** generate datasets)
- `ModelContract`, approved session options
- B1 reference store, `OutputCopyGuard`, Option C buffer pool, deferred comparer (`PendingCalibration`), paired Speedup gating, CLI reference modes
- `BatchSizeOneExecutor` for reference/repeatability helpers — not the M2 duration-estimation path and not the official study runner

---

## 2. Milestone 2 objectives

1. Implement the researcher-approved deterministic generator (PCG-XSH-RR 32 + approved float mapping).
2. Generate Pilot-256 with metadata and SHA-256; prove determinism and prefix identity.
3. Implement a **limited** Sequential duration-estimation path for `T256` / `T1` / `T2`.
4. Apply the complete approved N-selection procedure (including the approved tie-break).
5. Integrate existing correctness infrastructure without redesign, keeping duration-only measurements distinct from correctness-approved and official S1 results.
6. Leave Concurrent/Batch strategy implementation and the official five-repetition campaign out of M2 completion.

---

## 3. Scope and work packages

### WP1 — Deterministic dataset generation

#### Approved — explicit researcher decision: PRNG

| Item | Approved value |
|---|---|
| Variant | **PCG-XSH-RR 32** (32-bit output) |
| State width | 64-bit state |
| Multiplier | `6364136223846793005` |
| InitState / seed | `20261127` |
| InitSequence | `54` |
| Increment | `(InitSequence << 1) \| 1` |
| Output step | Standard `pcg32_random_r` (XSH-RR) |
| C# arithmetic | **Unchecked** integer arithmetic |
| Forbidden substitute | Do **not** use `System.Random` |

**Approved initialization procedure** (exact order):

1. Initialize `state` to zero.
2. Initialize `increment` using `(InitSequence << 1) | 1`.
3. Generate one PRNG output (discard / advance).
4. Add `InitState` to `state`.
5. Generate one more PRNG output (discard / advance).

After this procedure, subsequent outputs are the draws consumed by the dataset.

**Approved standard output step** (`pcg32_random_r` / PCG-XSH-RR): using the pre-advance state value conventionally named `oldstate`, advance `state = oldstate * Multiplier + increment`, then:

- `xorshifted = ((oldstate >> 18) ^ oldstate) >> 27` (uint32)
- `rot = oldstate >> 59` (uint32)
- return `(xorshifted >> rot) | (xorshifted << ((-(int)rot) & 31))` as `uint`

Document this variant, constants, initialization, and output step in the dataset specification when implementing. Do not invent an alternate PCG family member.

#### Approved — explicit researcher decision: float32 mapping

Preserve this **exact** operation order. Let `r` be the `uint` (uint32) output of PCG32:

```text
uint mantissa = r >> 8;
float u = mantissa * (1.0f / 16777216.0f);
float x = (u * 4.0f) - 2.0f;
```

Requirements:

- Use IEEE-754 **binary32** (`float` in C#).
- Preserve the specified operation order (do not algebraically rearrange in a way that changes binary32 results).
- Output range: **`[-2, 2)`**.

#### Approved dataset layout (research design + explicit generation rules)

- Element type: IEEE-754 float32
- Layout: NCHW, **sample-major**, contiguous
- One sample: `3 * 224 * 224 = 150528` values
- Each sample consumes **exactly 150528** PRNG outputs, in index order
- Sample indices start at zero: `n = 0, 1, …, N - 1`
- Every dataset size is generated **from sample zero** using the same seed and rules
- The first 256 samples of a larger dataset must be **bitwise identical** to Pilot-256
- Official / candidate files are **not** formed by appending to a smaller file

#### Metadata (proposed engineering recommendation for fields; identity rules approved)

Sidecar / specification records should include at least:

- `schemaVersion`, `generatedUtc`
- `sampleCount`, `channels=3`, `height=224`, `width=224`, `elementsPerSample=150528`
- `dataSeed` / InitState = `20261127`
- `prngAlgorithm` = PCG-XSH-RR 32 (with multiplier, InitSequence, increment formula)
- `floatMapping` id / description matching the approved three-step mapping
- `byteOrder` = `little-endian`
- `binaryFormat` = raw contiguous float32 NCHW sample-major
- `datasetSha256` of the exact on-disk binary bytes
- Optional: generator tool / git commit id

### WP2 — Dataset identity and storage

#### Approved — explicit researcher decision

- Store **binary** dataset files **outside Git** or under a **Git-ignored** path.
- Keep dataset specifications, metadata/sidecar records, and SHA-256 identity information **in the repository** as appropriate.
- SHA-256 is calculated over the **exact complete on-disk binary file bytes**.
- **Fail closed** on missing required metadata, wrong file length, or hash mismatch.
- **Do not commit large dataset binaries.**

Pilot-256 is only an initial pilot dataset, not automatically the final official dataset. After `N` is frozen, regenerate the final file from sample zero with the same approved seed and rules.

**Proposed path convention (engineering recommendation):** binaries under `results/datasets/` (gitignored `*.bin`); sidecars / specs under versioned docs or `results/datasets/*.json` as appropriate.

### WP3 — Limited Sequential duration-estimation path

**In scope for M2:**

- Sequential processing of samples `0..N-1`, one `Run` per sample (batch size 1)
- Timed duration-estimation `Execute` for `T256` / `T1` / `T2`
- Pre-timing verification gates

**Out of scope for M2:**

- Full official S1–B32 timed study runner
- Concurrent (`C2`/`C4`/`C8`) and Batch (`B8`/`B16`/`B32`) strategies
- Treating duration rows as official S1 or paired Speedup inputs

**Pre-timing gates:**

| Gate | Requirement |
|---|---|
| Model | Present; SHA-256 matches documented Model Zoo digest |
| Session | Approved CPU session options |
| Interface | Contract matches Milestone 1 expectations |
| Dataset | Target file loads; length/contract OK; SHA-256 recorded |
| Generator determinism | Regeneration / prefix tests defined for implementation (not yet executed) |
| Environment | AC power + Windows Best Performance for pilot duration measurements (**approved**) |

### WP4 — Pilot experiment and complete N-selection

#### Pilot timing vs official S1

`T256`, `T1`, and `T2` are **duration-estimation only** (see §1.2). They are not official S1 repetitions, findings, or Speedup inputs.

#### Approved — explicit researcher decision: pilot environment

- Conduct pilot duration measurements with the machine on **AC power**.
- Use Windows **Best Performance** power mode.
- Keep these conditions consistent with the official benchmark environment.
- Record relevant environment details with the evidence package.

#### Complete approved N-selection algorithm

**Constants:**

- Allowed `N`: multiples of 32 in `[256, 1024]`
- Target window: **10–20 seconds**; aim **15 seconds**
- `predicted(N) = T256 × (N / 256)`

**Approved — explicit researcher decision: N1 tie-break**

- If two permitted `N` values are **equally close** to the 15-second target, select the **smaller** `N`.

**Procedure** (otherwise unchanged):

1. Generate Pilot-256 from sample zero; measure Sequential duration-estimation time **`T256`**.
2. If **`T256 > 20` seconds**: **stop and reassess**. Do not change the model or scenario list.
3. If **`T256 × 4 < 10` seconds**: **stop and reassess**. Do not change the model, limits, or scenario list.
4. Otherwise consider all allowed `N` values whose `predicted(N)` lies within `[10, 20]` seconds:
   - If **no** allowed `N` produces a predicted duration within `[10, 20]` seconds: **stop and reassess**. Do not select an `N` outside the permitted predicted-duration window.
   - Otherwise choose **`N1`** among those permitted candidates that minimizes `|predicted(N1) − 15|`. **On a tie, choose the smaller `N1`.**
5. Generate a **new** dataset at `N1` from sample zero; measure **`T1`**; discard outputs (duration-only).
6. If `T1` is within `[10, 20]` seconds: **freeze `N1`** and that file.
7. If `T1` is outside the window:

   `N2 = clamp(32 × round((N1 × 15 / T1) / 32), 256, 1024)`

   with **midpoint rounding away from zero**. Do not adjust `N` by a single step of 32 outside this formula.
8. If **`N2 == N1`**: **stop and reassess**.
9. If predicted duration at clamped `N2` remains outside `[10, 20]` seconds (`T1 × (N2 / N1)` outside the window): **stop and reassess**.
10. Otherwise generate `N2` from sample zero; measure **`T2`**.
11. If `T2` is within `[10, 20]` seconds: **freeze `N2`**.
12. Else: **stop and reassess**. **No `N3`.**

Do **not** invent measured times or a numerical final `N` in this plan.

**Evidence package:** `T256` (and `T1`/`T2` as applicable); dataset SHA-256 values; environment notes (including AC / Best Performance); step outcomes; freeze or stop-and-reassess decision.

### WP5 — Correctness infrastructure integration

Reuse existing components; do not redesign.

| Component | M2 use |
|---|---|
| **B1** | Required before any **correctness-approved** result; **may be deferred** for pure duration-only pilot / N-selection |
| **S1** | Official Speedup baseline remains for M7; M2 duration path does not produce official S1 rows |
| Reference store | When correctness is in scope |
| `OutputCopyGuard` | Minimal timed-path safety copy if used; **not** acceptance |
| Option C pool | Only when retaining outputs for deferred validation; **not** required when outputs are discarded |
| Deferred validation | Outside timing |
| Pending tolerance | Default; `PendingCalibration` not summary-eligible; **do not invent** `atol`/`rtol` |
| Paired Speedup | Duration-estimation rows **must not** enter aggregation |

#### Timing boundary for duration-only measurements

**Before timing (outside Stopwatch):**

- Model/session loading and interface verification
- Dataset loading and identity verification
- Destination output buffer allocation
- **Fixed Sequential preparation:** exactly **60 seconds** of untimed Sequential execution on the same dataset `N` and Sequential configuration as the measurement being prepared (matches the official campaign preparation duration). Record completion and wall-clock duration.
- **Per-call warm-up:** after preparation and immediately before timed `Execute`, exactly **one full Sequential pass** over all `N` samples (one independent `Run` per sample, same path as timed measurement). Discard warm-up outputs. Record sample count and completion.

**Inside timed `Execute`:** tensor wrapping as needed; `InferenceSession.Run`; writing/copying outputs into the destination buffer (including minimal `OutputCopyGuard` checks if that helper performs the copy); disposal of per-call runtime values.

**Outside timing (after Execute):** Argmax; numerical comparison / correctness reporting; CSV / summaries.

Outputs may be discarded after each duration-only measurement.

#### Pilot environment preconditions (hard-fail)

Before any preparation or measurement for `T256` / `T1` / `T2`:

- AC power must be connected.
- Windows power mode must be **Best Performance** (or an accepted equivalent High / Ultimate Performance active scheme or Best Performance overlay; see implementation gate).

If either condition fails: **hard-fail** before preparation or timing. Do not continue with a warning. Report which condition failed.

---

## 4. Technical specifications summary

| Topic | Specification |
|---|---|
| PRNG | PCG-XSH-RR 32, 64-bit state, approved constants and init (**Approved — explicit researcher decision**) |
| Mapping | Approved three-step float32 mapping to `[-2, 2)` |
| Layout | float32 NCHW sample-major contiguous; 150528 values/sample |
| Identity | SHA-256 of complete on-disk binary bytes; fail closed |
| Storage | Binaries outside Git / gitignored; specs/sidecars/hashes in repo |
| Timing | Section 3 (WP5) timing boundary; duration-only may discard outputs |
| Pilot environment | AC power + Best Performance (**Approved — explicit researcher decision**) |
| N tie-break | Smaller `N` on equal distance to 15 s (**Approved — explicit researcher decision**) |

---

## 5. Execution sequence and dependencies

```text
[Researcher authorizes implementation of this approved plan]
        │
        ▼
WP1  Implement PCG generator + mapping → determinism / range / ordering tests
        │
        ▼
WP2  Generate Pilot-256 (gitignored binary) + sidecar + SHA-256
        │
        ▼
WP3  Limited Sequential duration-estimation Execute + gates
        │
        ▼
WP4  T256 → N-selection (N1/N2 as required) under AC + Best Performance
        │
        ▼
WP5  Correctness wiring when accepting correctness-approved results
        │
        ▼
M3      Concurrent and Batch strategy implementation
        │
        ▼
M7      Official benchmark execution and analysis (after frozen N and frozen tolerance)
```

**This planning document does not start that sequence.**

---

## 6. Acceptance criteria (for future implementation)

### WP1
- [ ] Documented PCG-XSH-RR 32 + init + mapping match this plan exactly
- [ ] Tests prove: deterministic fixed-seed output; bitwise equality across repeated generation; prefix identity Pilot-256 vs larger `N`; range `[-2, 2)`; float32 representation; sample ordering; file length
- [ ] No `System.Random`

### WP2
- [ ] Binaries not committed; sidecars/hashes/specs versioned as appropriate
- [ ] SHA-256 over exact file bytes; fail closed on metadata/length/hash errors
- [ ] Pilot labeled; regenerate-from-zero for candidates/final

### WP3
- [ ] Limited Sequential duration path only; correct timing boundary
- [ ] Not an S1–B32 study runner; scenario definitions unchanged

### WP4
- [ ] Complete N-selection + tie-break applied; freeze or stop-and-reassess from evidence
- [ ] AC + Best Performance recorded for pilot duration runs
- [ ] `T256`/`T1`/`T2` excluded from official findings and paired Speedup
- [ ] No invented `N`; no `N3`

### WP5
- [ ] Existing correctness APIs reused; duration-only does not force Option C retention
- [ ] B1 before correctness-approved acceptance; pending tolerance unchanged

**Do not invent test results or claim implementation exists.** These criteria apply only after implementation is separately authorized and executed.

---

## 7. Expected deliverables (after future authorization)

- Dataset specification reflecting approved PCG + mapping
- Generator + limited Sequential duration-estimation path + tests
- Pilot-256 binary (gitignored) + sidecar/hash records
- N-selection evidence note (not a performance paper)
- Updated milestone status when M2 closes

**Not M2 deliverables:** official benchmark tables; frozen `atol`/`rtol`; Concurrent/Batch strategies; paired Speedup research findings.

---

## 8. Risks and failure conditions

| Risk | Response |
|---|---|
| Deviating from approved PCG/mapping | Fail closed; datasets invalid |
| Committing large binaries | Forbidden by approved storage policy |
| Treating `T256`/`T1`/`T2` as official S1 | Explicitly forbidden |
| Inventing `N` or tolerances | Forbidden |
| Stop conditions | Stop and reassess; no silent protocol changes; no `N3` |

---

## 9. Explicitly deferred work

- Full official S1–B32 timed study runner
- Concurrent and Batch strategy implementation (**M3**)
- Official benchmark execution and analysis (**M7**)
- Tolerance calibration / freeze
- Publishing Throughput / Speedup findings
- Hybrid study-loop orchestration end-to-end

---

## 10. Remaining items

### Settled — removed from open-decision list

- PRNG algorithm (PCG-XSH-RR 32 + constants + init)
- Float32 mapping
- N1 tie-break (smaller `N`)
- Dataset binary storage policy (outside Git / gitignored)
- Pilot power-management conditions (AC + Best Performance)

### Genuinely unresolved implementation details (non-research)

No further research decisions are required to begin M2 implementation once separately authorized.

Optional packaging choices that do **not** change research meaning (engineering recommendations only):

- Exact sidecar filename schema and JSON field naming beyond the required identity content
- Exact CLI flag spelling for `--generate-dataset` and duration-estimation entry points
- Whether duration-only Execute uses `OutputCopyGuard` or an equivalent minimal copy into a pre-allocated buffer

Option C memory-budget defaults apply only when retained official output buffers are in scope; they are not blockers for discard-only duration measurements.

**Still open research-protocol item (not M2-specific):** production `atol` / `rtol` (calibration pending before official benchmarking).

---

## 11. Completion criteria for Milestone 2

M2 is complete only after separately authorized implementation meets Sections 6–7, documentation records expanded M2 completion without claiming M7 results, and the researcher signs off. This document alone does **not** complete Milestone 2.

---

## Authorization statement

**Planning / documentation only.**

This finalized plan records researcher-approved decisions for review. It does **not** authorize implementation, dataset generation, B1 reference generation, calibration, pilot timing, benchmark execution, commit, or push.
