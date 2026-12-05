# WP3 Sequential Duration Estimation / N-Selection Record

**Status:** Duration estimation **completed**. Final sample count **frozen at N = 480** (N1).  
**T256 / T1 are duration-estimation measurements only** — not official S1 repetitions, not performance findings, and must not enter paired Speedup aggregation.

No Concurrent/Batch strategies, B1 reference generation, tolerance calibration, or official benchmark campaign was executed as part of this record.

## Environment gate

| Check | Result |
|---|---|
| AC power | **PASS** — Online (AC) |
| Best Performance | **PASS** — `PowerGetEffectiveOverlayScheme` → `ded574b5-45a0-4f42-8737-46345c09c238` |
| Base power scheme | Balanced (`381b4222-f694-41f0-9685-ff5bb260df2e`) |
| Registry `ActiveOverlayAc` | `(none)` — diagnostic only; not used to fail the gate |

## Measurements (approved procedure)

Each measurement: 60 s untimed Sequential preparation → one full Sequential warm-up pass → timed Sequential Execute.

| Label | N | Timed duration (s) | Prep (s) | Warm-up (s) | Dataset SHA-256 |
|---|---:|---:|---:|---:|---|
| T256 | 256 | **7.9531199** | 60.0263614 | 8.5203857 | `b88464a067483b691b1331038ba751a31c64b84672501d8387540e5ba0d592ba` |
| T1 | 480 | **14.5556641** | 60.0073943 | 14.5786391 | `a1cbe6ca11473f7479d2a5af40435834435960c87dd5045be1aad6788f156e35` |
| T2 | — | **not executed** | — | — | — |

## N-selection

- `predicted(N) = T256 × (N / 256)`
- T256 stop conditions: not triggered (`T256 ≤ 20` and `T256×4 ≥ 10`)
- **N1 = 480** (predicted ≈ 14.912 s; closest to 15 s among candidates in `[10, 20]`)
- **T1 = 14.5556641 s** ∈ `[10, 20]` → **freeze N1**
- **N2 / T2:** not required

## Frozen dataset

| Field | Value |
|---|---|
| Frozen N | **480** |
| Binary | `results/datasets/dataset-n480-seed20261127-pcg32.bin` (Git-ignored) |
| Sidecar | `results/datasets/dataset-n480-seed20261127-pcg32.meta.json` |
| Byte length | 289013760 |
| SHA-256 | `a1cbe6ca11473f7479d2a5af40435834435960c87dd5045be1aad6788f156e35` |

## Evidence

`results/processed/wp3-n-selection-evidence.json`
