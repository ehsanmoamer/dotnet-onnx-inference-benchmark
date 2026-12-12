# Research Protocol

This page records the approved protocol for the benchmark that has not yet been run. Milestone 1 implemented only model loading, interface validation, and two functional inference checks. It did not implement this protocol.

Research decisions RD-1 through RD-9 for Milestone 7 calibration, gating, Raw persistence, and B1 lifecycle are **closed** as recorded below and in [M7_RD_CLOSURE.md](M7_RD_CLOSURE.md). Exact numeric `atol`/`rtol` values remain **unset** until calibration observations are executed under separate authorization, a frozen policy file with explicit approval evidence is written, and G4 is verified.

Related pages: [overview](RESEARCH_OVERVIEW.md), [environment](EXPERIMENTAL_ENVIRONMENT.md), [milestones](MILESTONES.md), [references](REFERENCES.md).

## Model

| Item | Approved value |
|---|---|
| Source | ONNX Model Zoo ResNet-18 v1 |
| File | `resnet18-v1-7.onnx` |
| Input | `float32[N, 3, 224, 224]` |
| Output | `float32[N, 1000]` |
| Batch axis | Dynamic Batch |

Milestone 1 observed input `data` with dimensions `[-1, 3, 224, 224]` and symbolic name `N`, and output `resnetv15_dense0_fwd` with dimensions `[-1, 1000]` and symbolic name `N`. The file hash is recorded in the [repository README](../README.md). The model file is not modified.

## Runtime

| Item | Approved value |
|---|---|
| Package | `Microsoft.ML.OnnxRuntime` 1.32.0 |
| Application | .NET 10, C# |
| Target | `net10.0` |
| Execution provider | CPU only |
| Execution mode | `ORT_SEQUENTIAL` |
| Intra-op threads | 1 |
| Inter-op threads | 1 |
| Graph optimization | `ORT_ENABLE_ALL` |

Intra-op parallelism is parallelism inside one operator. Inter-op parallelism is parallelism across operators, and ONNX Runtime creates that thread pool when execution mode is parallel. This study keeps both controls fixed so they are not confused with request-level concurrency.

Request-level concurrency means several callers invoke `Run` on one shared `InferenceSession`. Batch execution means one caller invokes `Run` with a first dimension greater than 1. Those are the factors under study. They are not intra-op thread counts.

The Milestone 1 program selects the CPU provider with `AppendExecutionProvider_CPU(1)`. In the 1.32 API, the argument `1` means the CPU arena is used. That is the session configuration already in the program. It is not a separate tuning experiment.

## Eight approved scenarios

| ID | Strategy | Workers | Batch size |
|---|---|---:|---:|
| S1 | Sequential | 1 | 1 |
| C2 | Concurrent | 2 | 1 |
| C4 | Concurrent | 4 | 1 |
| C8 | Concurrent | 8 | 1 |
| B1 | Batch | 1 | 1 |
| B8 | Batch | 1 | 8 |
| B16 | Batch | 1 | 16 |
| B32 | Batch | 1 | 32 |

S1 is the baseline: one caller and one sample per `Run`.

C2, C4, and C8 are request-level worker counts. C8 means eight request-level workers. Eight is greater than the six physical Performance-cores on the development processor. The Windows thread pool schedules those workers. The protocol does not assign workers to Performance-cores or Efficient-cores, does not record that placement, and does not claim it.

B8, B16, and B32 ask whether a larger Batch changes total time. B1 uses the Batch code path with one sample. Its purpose is to show the cost of that path when the batch size is 1, so a later difference at batch size 8, 16, or 32 can be read against B1 as well as against S1. B1 is not a second name for S1.

Every scenario processes the same final sample count `N` and the same samples. `N` is a multiple of 32, so every worker count and every batch size divides the workload with no remainder.

These scenarios are approved. Strategy executors for all eight IDs are implemented in Milestone 3 (implementation validation only). Official five-repetition benchmarking remains Milestone 7 and is not authorized by implementation alone.

## Dataset

The official inputs are synthetic `float32` tensors in NCHW layout. One sample is `3 * 224 * 224` values. Sample `n` occupies a contiguous region of the flat buffer.

Approved generation rules:

- Data seed / InitState: `20261127`. This seed is only for the inputs. Scenario-order seeds are separate.
- Sample order: `n = 0, 1, ..., N - 1`.
- Each sample consumes exactly 150,528 draws, in index order.
- Each draw is mapped into the half-open interval `[-2, 2)`.
- The same seed and the same rules are used for every dataset size. After the final `N` is chosen, the official dataset is generated again from sample 0. It is not formed by appending to the pilot file.
- Under a generator that consumes a fixed number of draws per sample, the first 256 samples of a larger dataset are the pilot samples. The official runs still read the newly written final file.
- All official scenarios use that one file. A hash mismatch stops the run.
- Binary dataset files are stored outside Git or under a Git-ignored path. Specifications, sidecars, and SHA-256 identity records belong in the repository as appropriate. SHA-256 covers the exact complete on-disk binary file bytes. Fail closed on missing required metadata, wrong length, or hash mismatch.

**Approved PRNG (explicit researcher decision).** Algorithm: **PCG-XSH-RR 32** with 64-bit state. Multiplier `6364136223846793005`. InitState / seed `20261127`. InitSequence `54`. Increment `(InitSequence << 1) | 1`. Use the standard PCG initialization procedure and standard `pcg32_random_r` output step. Use unchecked integer arithmetic in C#. Do **not** substitute `System.Random`.

Approved initialization order: (1) state ← 0; (2) set increment from InitSequence; (3) generate one output; (4) state ← state + InitState; (5) generate one more output.

**Approved float32 mapping (exact order).** For each uint32 output `r`:

```text
uint mantissa = r >> 8;
float u = mantissa * (1.0f / 16777216.0f);
float x = (u * 4.0f) - 2.0f;
```

Use IEEE-754 binary32. Range `[-2, 2)`. Full constants and the Milestone 2 work packages are recorded in [MILESTONE2_EXECUTION_PLAN.md](MILESTONE2_EXECUTION_PLAN.md). Implementation of the generator is not authorized by documentation alone.

The Milestone 1 functional checks use a different local generator. Those values are not the official dataset.

### Pilot sample count

The pilot dataset of 256 samples is only for the first Sequential **duration-estimation** timing, called `T256`. It is not the official dataset unless the final `N` is 256, in which case the official file is still generated from the rules above. `T256`, `T1`, and `T2` are not official S1 benchmark repetitions, not performance findings, and not paired Speedup inputs. **S1** remains the official Performance Speedup baseline for the official campaign.

Pilot duration measurements use AC power and Windows Best Performance as **mandatory hard-fail preconditions**, consistent with the official benchmark environment, and record relevant environment details. Before each of `T256`, `T1`, and `T2`: perform exactly **60 seconds** of untimed Sequential preparation on the same dataset `N`, then exactly **one full Sequential warm-up pass** over all `N` samples (both outside the timed interval).

Allowed values of `N` are the multiples of 32 from 256 through 1024. The target window for one Sequential duration-estimation execution is 10 to 20 seconds. The aim point inside that window is 15 seconds. Define `predicted(N) = T256 * (N / 256)`.

1. Generate the 256-sample pilot dataset and measure `T256` with the limited Sequential duration-estimation path.
2. If `T256` is above 20 seconds, stop. No allowed `N` can enter the window, because `N` cannot be reduced below 256. Do not change the model or the scenario list.
3. If `T256 * 4`, the predicted duration at 1024 samples, is below 10 seconds, stop and reassess. Do not change the model, the limits 256 and 1024, or the scenario list.
4. Otherwise consider all allowed `N` values whose `predicted(N)` lies inside 10 to 20 seconds. **If no allowed `N` produces a predicted duration within `[10, 20]` seconds, stop and reassess** — do not select an `N` outside the permitted predicted-duration window. Otherwise set `N1` to the candidate that minimizes the absolute difference between `predicted(N)` and 15 seconds. **If two permitted values are equally close to 15 seconds, select the smaller `N`.**
5. Generate the full dataset at `N1` from sample zero and measure Sequential duration-estimation time `T1` on that file. Discard those output values. This run only checks duration.
6. If `T1` is inside 10 to 20 seconds, freeze `N1` and that file. A duration inside the window is accepted even when it is not equal to the linear prediction.
7. If `T1` is outside the window, recalculate from the measured duration, with midpoint rounding away from zero:

   `N2 = clamp(32 * round((N1 * 15 / T1) / 32), 256, 1024)`

   Do not adjust `N` by a single step of 32 samples.
8. If `N2` equals `N1`, or if `T1 * (N2 / N1)` is outside 10 to 20 seconds because of the clamp, stop and reassess.
9. Otherwise generate the dataset at `N2` from sample zero and measure `T2`. If `T2` is inside the window, freeze `N2`. If it is outside, stop. There is no further candidate (`N3` is not permitted).

A stop does not silently change the model, the sample-count limits, or the eight scenarios. Continuing outside the window requires an explicit later decision.

Dataset generation, Pilot-256, the limited Sequential duration-estimation path, and N-selection belong to **Milestone 2** (see [MILESTONES.md](MILESTONES.md) and [MILESTONE2_EXECUTION_PLAN.md](MILESTONE2_EXECUTION_PLAN.md)). Concurrent and Batch strategy implementation belongs to **Milestone 3**. Official benchmark execution and analysis remain **Milestone 7**.

## Execution and measurement

One shared `InferenceSession` is used for all scenarios. Mutable input and output buffers are private to the caller that writes them. `Run` is not wrapped in an additional lock.

- Sequential: one inference call per sample.
- Concurrent: one inference call per sample. The sample range is split into contiguous partitions, one partition per worker. The specified worker count is the number of `Task.Run` items. `Task.WaitAll` waits for them. That task creation and wait are inside the timed `Execute` method. An untimed warm-up uses the same pattern before the timed call. No long-lived worker pool is introduced.
- Batch: one inference call per batch. Preparing the batch is inside the timed region. If the samples are already contiguous, preparation is the view over those samples. If the API requires a copy, that copy is inside the timed region. No extra copy is added only to create work.

The primary duration is the wall-clock time of `Execute`.

Included in that time:

- Tensor creation or wrapping.
- Batch preparation.
- `InferenceSession.Run`.
- Writing outputs into the result buffer.
- Disposal of per-call runtime values.
- For Concurrent scenarios, `Task.Run` and `Task.WaitAll`.

Excluded from that time:

- Model loading and session construction.
- Dataset generation and dataset loading.
- The fixed preparation interval and the per-scenario warm-up.
- Argmax calculation.
- Numerical comparison and other correctness analysis.
- CSV writing and summary generation.

Official execution, after `N` and the tolerance policy are fixed:

- Five repetitions.
- Scenario order randomized inside each repetition. The order seed is `20261127 + repetition`, recorded with the run, and kept separate from the data seed.
- A warm-up of the same strategy before its timed call.
- The machine on AC power, with Windows set to Best Performance. The active power source is recorded. The operator records the power mode. Reading a power-scheme identifier does not by itself prove the position of the performance slider.
- A fixed untimed Sequential preparation of 60 seconds before the official repetitions. This preparation moves the run away from a cold start. It does not establish that temperature or frequency stayed constant.
- No affinity pinning and no forced change to turbo behavior.
- No claim about which core executed which worker.

Preparation and environment details are recorded with the run. They are conditions, not performance results.

Raw rows are written as soon as a scenario finishes and are not edited later. A raw row contains the observed configuration and the measured elapsed time, plus direct diagnostics such as garbage-collection counts and working set. Paired Speedup is calculated only after every scenario in that repetition has a raw row, using the Sequential time from the same repetition:

`paired speedup = elapsed time of S1 in repetition r / elapsed time of the scenario in repetition r`

Derived tables are written separately. Summary statistics are computed from the raw elapsed times and those derived speedups. The raw file remains unchanged.

Planned locations, currently empty:

- [results/raw/](../results/raw/) for raw measurements.
- [results/processed/](../results/processed/) for derived speedups and summaries.
- [results/figures/](../results/figures/) for later figures.

## Metrics

The planned metrics are:

| Metric | Definition |
|---|---|
| Total elapsed time | Timed `Execute` duration for the full workload |
| Throughput | Successfully processed samples divided by elapsed time, in samples per second. The divisor is the sample count, not the number of batches or calls |
| Paired Speedup | Sequential elapsed time from the same repetition divided by the scenario elapsed time |
| Numerical agreement | Comparison of output values against the **B1** reference store, using one common tolerance policy once that policy is calibrated and frozen |
| Argmax agreement | Per-sample argmax comparison, stored as a diagnostic and not used as the sole acceptance rule |
| GC and memory diagnostics | Collection counts, allocated bytes, and working set observed around the timed call |

No values of these metrics exist. Milestone 1 did not time the workload for comparison.

## Correctness and tolerance

Three different requirements must stay separate:

| Concern | Meaning | Current state |
|---|---|---|
| Determinism | The same seed and the same specified generator produce the same dataset | PRNG and mapping are approved (PCG-XSH-RR 32); the deterministic generator is implemented (WP1), and Pilot-256 has been generated and verified (WP2). These artifacts establish dataset reproducibility; they are not performance evidence. When a fixed dataset file is used, its SHA-256 is the identity control |
| Functional correctness | The call returns the expected shape and finite values | Demonstrated in Milestone 1 for batch sizes 1 and 8 on the functional inputs only |
| Numerical agreement | Outputs from different strategies agree with the **B1** reference within a stated tolerance | Infrastructure implemented; **atol/rtol remain pending calibration** |

**S1** remains the Performance Speedup baseline. **B1** is the Output Correctness Reference.

Implementation details (reference store, locks, Option C buffer pool, `OutputCopyGuard` versus deferred validation, failure-handling primitives versus deferred hybrid study-loop orchestration, paired Speedup gating, and CLI commands) are documented in [OUTPUT_CORRECTNESS.md](OUTPUT_CORRECTNESS.md).

### Closed Milestone 7 tolerance / gating decisions (RD-1 … RD-9)

| ID | Decision (summary) |
|---|---|
| **RD-1** | Calibrate on frozen N=480 only vs authoritative B1; sample split calibration 0–95 / confirmation 96–479; all eight scenarios; outside timed Execute; never use WP3 or official timings |
| **RD-2** | One common `(atol, rtol)`; formula `|x - r| <= atol + rtol * \|r\|`; transparent candidate reports; no silent freeze; confirmation is independent acceptance (no auto-enlarge); G4 needs durable approved numeric policy |
| **RD-3** | Formula only — no near-zero / denormal special cases; rel-diff stats may be undefined where division is undefined |
| **RD-4** | B1 create/verify before calibration observations; runner load/verify only |
| **RD-5** | G6 is a hard pre-campaign gate: all eight scenarios must pass confirmation under frozen policy |
| **RD-6** | No resume/retry; new `runId` + full 5×8 on restart; preserve persisted Raw records |
| **RD-7** | AC + Best Performance hard; record diagnostics; no invented thermal thresholds or quantitative thermal claims |
| **RD-8** | After G4 freeze or campaign start, B1 immutable for that study; change requires new study identity + recalibrate/reconfirm/refreeze |
| **RD-9** | Protocol is normative; plan tracks gates; frozen policy carries `policyId`, values, formula/version, dataset/B1 SHAs, procedure id, approval evidence |

**Numeric `atol`/`rtol` are not frozen yet.** Calibration observations, B1 N=480 artifact generation, confirmation execution, and the official 5×8 campaign each require separate explicit authorization. Bitwise equality and Top-1 agreement remain diagnostics only.

No official benchmark may be reported until a frozen policy with approval evidence exists and G4–G8 pass. A table of elapsed times without an accepted rule for output agreement would not meet the protocol.

Raw timing records require a usable elapsed value, are immutable, and are separate from deferred validation records. Repetition manifests (seed `20261127 + repetition`, shuffle/PRNG identity, ordered scenario IDs) must be persisted before the first timed scenario of that repetition.
