# Milestone 7 — Official Benchmark Results

**Status:** Empirical campaign **completed** (G4–G8). This page reports **measured** outcomes and **labeled interpretation** only.  
**Campaign run ID:** `m7-g8-20261212075554Z`  
**Repository `git` HEAD at campaign:** `636fab596b382b934dfe7f0422dd138389404244`

Related pages: [research protocol](RESEARCH_PROTOCOL.md), [milestones](MILESTONES.md), [execution plan](MILESTONE7_EXECUTION_PLAN.md), [environment](EXPERIMENTAL_ENVIRONMENT.md), [output correctness](OUTPUT_CORRECTNESS.md).

---

## Summary

On the frozen **N = 480** workload, **40 official timed executes** completed (five repetitions × eight scenarios). Every timed run produced a Raw timing record; deferred validation against the B1 reference under the frozen tolerance policy reported **summary-eligible** correctness for **all 40** runs (`maxAbsDiff = 0` on full-sample comparison).

**Measured aggregates (mean over five repetitions, N = 480):**

| Scenario | Mean elapsed (ms) | Mean throughput (samples/s) | Median paired speedup vs S1 |
|---|---:|---:|---:|
| S1 | 14,128 | 34.0 | — |
| C2 | 7,281 | 65.9 | 1.94 |
| C4 | 4,048 | 118.6 | 3.51 |
| **C8** | **2,688** | **178.6** | **5.25** |
| B1 | 14,116 | 34.0 | 1.01 |
| B8 | 13,697 | 35.0 | 1.02 |
| B16 | 13,666 | 35.1 | 1.03 |
| B32 | 13,910 | 34.5 | 1.04 |

Throughput uses **480 / elapsed_seconds** ([protocol](RESEARCH_PROTOCOL.md)). Paired speedup uses **S1 elapsed / scenario elapsed** within each repetition, including only pairs where both sides are summary-eligible ([`PairedSpeedupAggregator`](../src/ParallelInferenceResearch/Measurement/PairedSpeedupAggregator.cs)); all **35** non-baseline pairs were included (`excluded_* = 0`).

---

## Methodology

### Study design

The approved design is documented in [RESEARCH_PROTOCOL.md](RESEARCH_PROTOCOL.md) and [MILESTONE7_EXECUTION_PLAN.md](MILESTONE7_EXECUTION_PLAN.md). Salient points:

- **Eight scenarios:** S1 (Sequential), C2/C4/C8 (request-level concurrency), B1/B8/B16/B32 (dynamic batch axis).
- **Official campaign:** five repetitions; scenario order randomized **per repetition** with seed `20261127 + repetition`; **40** timed executes total.
- **Preparation:** one untimed Sequential phase before the repetition loop (protocol target **60 s**).
- **Per timed execute:** same-strategy untimed warm-up (throwaway buffer), then timed execute into a preallocated official buffer (Option C pool).
- **Timing boundary:** model load, dataset load, preparation, and warm-up are outside the scenario Stopwatch; tensor wrap, `Run`, and verified output copy are inside ([executors](../src/ParallelInferenceResearch/Inference/)).
- **Correctness:** deferred numerical comparison vs B1 **after** timing, using the frozen common `(atol, rtol)` policy; Raw timing rows and validation rows are **separate immutable** artifacts.

WP3 duration measurements (`T256`, `T1`) were used only for N-selection and **do not** appear in these tables.

### Dataset identity

| Field | Value |
|---|---|
| Frozen N | **480** |
| Binary | `results/datasets/dataset-n480-seed20261127-pcg32.bin` |
| Byte length | 289,013,760 |
| SHA-256 | `a1cbe6ca11473f7479d2a5af40435834435960c87dd5045be1aad6788f156e35` |
| PRNG / seed | PCG-XSH-RR 32, InitState `20261127` ([DATASET_SPECIFICATION.md](DATASET_SPECIFICATION.md)) |

### Model and runtime

| Item | Value |
|---|---|
| Model | `models/resnet18-v1-7.onnx` (Model Zoo ResNet-18 v1) |
| Model SHA-256 | `4e8f8653e7a2222b3904cc3fe8e304cd8b339ce1d05fd24688162f86fb6df52c` |
| ONNX Runtime | 1.32.0, CPU EP |
| Application | .NET 10 (`net10.0`) |
| Session | `ORT_SEQUENTIAL`, intra-op 1, inter-op 1, `ORT_ENABLE_ALL` |

Full hardware context: [EXPERIMENTAL_ENVIRONMENT.md](EXPERIMENTAL_ENVIRONMENT.md) (Intel Core i7-12650H, 16 logical processors, ~15.7 GiB RAM, Windows 11 build 22631).

### Campaign environment (G8 record)

Recorded in `official-campaign-summary.json` at campaign start:

| Check | Result |
|---|---|
| AC power | **Online** |
| Windows Best Performance | **Satisfied** |
| Host name | `TARH-MOAMER-LPT` |

No CPU temperature or per-core frequency time series was captured ([protocol RD-7](M7_RD_CLOSURE.md)).

---

## Correctness and gates

### Frozen tolerance (G4)

| Field | Value |
|---|---|
| Policy ID | `m7-shared-atol1e-6-rtol1e-6-v1` |
| atol / rtol | `1.0e-6` / `1.0e-6` (shared across all eight scenarios) |
| Formula | `\|x − r\| ≤ atol + rtol · \|r\|` (`protocol-raw-score-v1`) |
| Policy file | `results/processed/calibration/frozen-tolerance-policy-m7-shared-1e-6.json` |
| Policy SHA-256 | `83bd74f0cf68d2046c56f23037769368a64704a9c13143d96321dab80d7517b3` |
| Approval evidence | `results/processed/calibration/g4-approval-evidence-m7-shared-1e-6.json` |
| Approval SHA-256 | `c4bf68adae9a97c5043c4cc766e9858efe61aa9d9bc10edab0b44e21e992e696` |

Calibration observations (partition samples **0–95**, not a freeze):  
`results/processed/calibration/calibration-evidence-m7-cal-20261212071853Z.json` — SHA-256 `075fb8fcd17b43b1244b6debbfce4f3ba38e0436e9b18bbe37142ae317c2852f`.

### B1 reference (G5)

| Field | Value |
|---|---|
| Directory | `results/references/b1-n480/` |
| Manifest | `reference-b1.meta.json` |
| Binary | `reference-b1-2bee7559b469688e31e53458d5219861081a3ba69dc794d71e26c5fc81780ef9.bin` |
| Reference SHA-256 | `2bee7559b469688e31e53458d5219861081a3ba69dc794d71e26c5fc81780ef9` |
| Reference scenario | B1, 480 × 1000 float32 logits |

### Confirmation (G6)

Hold-out partition samples **96–479** (384 samples); all eight scenarios summary-eligible before G8.

| Artifact | SHA-256 |
|---|---|
| `results/processed/calibration/g6-confirmation-evidence-m7-g6-20261212075023Z.json` | `b7b8c584d17cf45056ea9400b584bf4aee985937e8c3e1c4b1318549fd2296f9` |

### Official campaign (G8)

| Outcome | Detail |
|---|---|
| Timed runs | **40 / 40** |
| G8 status | **Pass** (`g8-official-campaign-pass`) |
| Campaign evidence | `results/processed/official-campaign-m7-g8-20261212075554Z/g8-official-campaign-evidence-m7-g8-20261212075554Z.json` |
| Evidence SHA-256 | `2dd8d40700d83bf65927ab1de5ea9fc7971c119e8d7ea4b61fca96687fcde1e7` |
| Correctness (post-campaign) | All **40** deferred validations **Valid**, summary-eligible, `maxAbsDiff = 0` |

Prior structural **G7** dry-run (no official timing) is recorded under `results/processed/m7-dry-run/` and is not a performance result.

---

## Performance results

### Aggregates (derived from Raw records)

Source: `results/processed/official-campaign-m7-g8-20261212075554Z/official-campaign-summary.json` (SHA-256 `555902ffec0c1d6be9ab30535fe97b0821f8052fe90629f8e426069de684769b`).

| Scenario | Median elapsed (ms) | Mean elapsed (ms) | Mean throughput (samples/s) | Median speedup vs S1 |
|---|---:|---:|---:|---:|
| S1 | 14,059 | 14,128 | 34.0 | — |
| C2 | 7,248 | 7,281 | 65.9 | 1.94 |
| C4 | 4,034 | 4,048 | 118.6 | 3.51 |
| C8 | 2,693 | 2,688 | 178.6 | 5.25 |
| B1 | 14,122 | 14,116 | 34.0 | 1.01 |
| B8 | 13,719 | 13,697 | 35.0 | 1.02 |
| B16 | 13,619 | 13,666 | 35.1 | 1.03 |
| B32 | 13,773 | 13,910 | 34.5 | 1.04 |

### Median paired speedup vs S1 (visual)

```mermaid
xychart-beta
    title "Median paired speedup vs S1 (5 repetitions, N=480)"
    x-axis [C2, C4, C8, B1, B8, B16, B32]
    y-axis "Speedup" 0 --> 6
    bar [1.94, 3.51, 5.25, 1.01, 1.02, 1.03, 1.04]
```

### Per-repetition elapsed time (ms)

Raw source: `…/official-campaign-m7-g8-20261212075554Z/raw/*.json` (40 files).

| Rep | S1 | C2 | C4 | C8 | B1 | B8 | B16 | B32 |
|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 0 | 14,333 | 7,220 | 4,034 | 2,693 | 14,177 | 13,620 | 13,579 | 13,773 |
| 1 | 14,058 | 7,310 | 4,112 | 2,680 | 14,122 | 13,728 | 13,647 | 14,991 |
| 2 | 14,138 | 7,248 | 4,080 | 2,721 | 14,057 | 13,578 | 13,619 | 13,812 |
| 3 | 14,059 | 7,388 | 4,010 | 2,696 | 13,972 | 13,840 | 13,878 | 13,422 |
| 4 | 14,051 | 7,241 | 4,003 | 2,651 | 14,251 | 13,719 | 13,609 | 13,553 |

Rounding is to three significant figures for display; exact values remain in Raw JSON.

### Paired speedup by repetition

| Rep | C2 | C4 | C8 | B1 | B8 | B16 | B32 |
|---:|---:|---:|---:|---:|---:|---:|---:|
| 0 | 1.99 | 3.55 | 5.32 | 1.01 | 1.05 | 1.06 | 1.04 |
| 1 | 1.92 | 3.42 | 5.25 | 0.995 | 1.02 | 1.03 | 0.938 |
| 2 | 1.95 | 3.47 | 5.20 | 1.01 | 1.04 | 1.04 | 1.02 |
| 3 | 1.90 | 3.51 | 5.21 | 1.01 | 1.02 | 1.01 | 1.05 |
| 4 | 1.94 | 3.51 | 5.30 | 0.986 | 1.02 | 1.03 | 1.04 |

Values are from the processed summary `speedup` array (paired, per repetition).

---

## Interpretation (not additional measurement)

The following statements are **interpretation** of the tables above on **this machine, stack, and workload** only. They are not universal laws and are **not** statistical generalizations.

1. **Concurrent scaling:** Among concurrent scenarios, **C8** achieved the lowest mean elapsed time and highest mean throughput in this campaign. Median paired speedup vs S1 reached **~5.25×** for C8, with C4 and C2 at ~3.5× and ~1.9× respectively. The study does not attribute these gains to specific cores or scheduler placements ([protocol](RESEARCH_PROTOCOL.md)).

2. **Batch strategies:** B8, B16, and B32 showed only **~1.02–1.04×** median speedup vs S1—marginally faster than S1 in most repetitions, and near parity with **B1** (~1.01×). On this CPU/session configuration, **larger batch sizes did not produce the large gains observed under concurrency**.

3. **B1 vs S1:** B1 mean elapsed (~14.1 s) was essentially equal to S1 (~14.1 s), consistent with using different executors with batch size 1 vs strict sequential call pattern.

4. **Best measured scenario:** Under the reported aggregates, **C8** is the **best-performing approved scenario** in wall-clock time and throughput for processing all 480 samples once.

---

## Limitations and known deviations

| Item | Disclosure |
|---|---|
| **Runner harness** | The in-repo `OfficialBenchmarkRunner` performs **dry-run / gate preflight only** and does not execute the timed loop. G8 was executed with an **external temporary harness** that called the same project types (`ScenarioExecutor`, `RepetitionManifest`, `OfficialRawTimingRecord`, `DeferredValidationRecord`, `PairedSpeedupAggregator`). Timing semantics follow the approved executors; the deviation is **operational entrypoint**, not a changed Stopwatch boundary. |
| **Preparation duration** | Logged campaign preparation was **~70.1 s** wall time for **~2400** sequential samples processed, vs the **60 s** protocol target. The harness stopped full S1 passes when `elapsed < 60 s`, so the **last pass could extend beyond 60 s**. Preparation remains **outside** timed scenarios; only the logged prelude length differs from WP3’s sample-granular stop. |
| **Thermal / frequency** | **No quantitative thermal-throttling threshold** was defined or enforced (RD-7). AC power and Best Performance were required and recorded; temperature and per-core clocks were **not** logged. |
| **Repetitions** | Only **five** repetitions per scenario were run. Reported means/medians are **descriptive**; **do not** infer statistical significance, confidence intervals, or reproducibility on other hardware without new data. |
| **Single environment** | One laptop-class CPU, one OS build, one ORT version. Results may not transfer to other providers, batching policies, or models. |

---

## Artifact index (traceability)

Campaign root: `results/processed/official-campaign-m7-g8-20261212075554Z/`

| Role | Path | SHA-256 |
|---|---|---|
| G8 campaign evidence | `…/g8-official-campaign-evidence-m7-g8-20261212075554Z.json` | `2dd8d40700d83bf65927ab1de5ea9fc7971c119e8d7ea4b61fca96687fcde1e7` |
| Processed summary | `…/official-campaign-summary.json` | `555902ffec0c1d6be9ab30535fe97b0821f8052fe90629f8e426069de684769b` |
| Correctness table | `…/correctness.csv` | `fda445ecf599cb1c66ef1da110d4b8cc7d4061b6df17bd17975f5feb75d5b389` |
| Raw timing (40) | `…/raw/raw-*.json` | Per-file hashes listed in G8 evidence `artifacts.rawPaths` |
| Deferred validation (40) | `…/validation/validation-*.json` | Per-file hashes in `artifacts.validationPaths` |
| Repetition manifests (5) | `…/manifests/repetition-manifest-*.json` | Per-file hashes in `artifacts.manifestPaths` |

Immutable inputs and calibration chain:

| Role | Path | SHA-256 |
|---|---|---|
| Official dataset | `results/datasets/dataset-n480-seed20261127-pcg32.bin` | `a1cbe6ca11473f7479d2a5af40435834435960c87dd5045be1aad6788f156e35` |
| B1 reference binary | `results/references/b1-n480/reference-b1-….bin` | `2bee7559b469688e31e53458d5219861081a3ba69dc794d71e26c5fc81780ef9` |
| Frozen tolerance policy | `results/processed/calibration/frozen-tolerance-policy-m7-shared-1e-6.json` | `83bd74f0cf68d2046c56f23037769368a64704a9c13143d96321dab80d7517b3` |
| G4 approval | `results/processed/calibration/g4-approval-evidence-m7-shared-1e-6.json` | `c4bf68adae9a97c5043c4cc766e9858efe61aa9d9bc10edab0b44e21e992e696` |
| Calibration evidence | `results/processed/calibration/calibration-evidence-m7-cal-20261212071853Z.json` | `075fb8fcd17b43b1244b6debbfce4f3ba38e0436e9b18bbe37142ae317c2852f` |
| G6 confirmation | `results/processed/calibration/g6-confirmation-evidence-m7-g6-20261212075023Z.json` | `b7b8c584d17cf45056ea9400b584bf4aee985937e8c3e1c4b1318549fd2296f9` |

---

## Disclaimer

These numbers are **official study measurements** under the approved protocol and frozen artifacts listed above. They do **not** by themselves prove optimality, safety for production deployment, or behavior on other machines. Any figure quoted externally should cite the campaign run ID, dataset hash, policy ID, and this document.