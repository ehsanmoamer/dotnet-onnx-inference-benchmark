# Pilot-256 Dataset Record

**Status:** Pilot-256 has been **generated and independently verified**.  
**This is not a timing experiment.** No `T256` / `T1` / `T2` measurement, N-selection, B1 reference generation, calibration, or official benchmark was performed as part of this record.

## Artifact

| Field | Value |
|---|---|
| Relative binary path | `results/datasets/pilot-256.bin` |
| Relative metadata path | `results/datasets/pilot-256.meta.json` |
| Sample count | 256 |
| Channels / Height / Width | 3 / 224 / 224 |
| Elements per sample | 150528 |
| Total float32 elements | 38535168 |
| Binary byte length | **154140672** |
| SHA-256 (complete file bytes) | `b88464a067483b691b1331038ba751a31c64b84672501d8387540e5ba0d592ba` |
| Data seed (InitState) | 20261127 |
| InitSequence | 54 |
| PRNG | PCG-XSH-RR-32 |
| Float mapping | approved three-step binary32 mapping to `[-2, 2)` |
| Byte order / format | little-endian; raw sample-major NCHW float32 |
| Git policy | Binary is **Git-ignored** (`results/datasets/**/*.bin`). Sidecar metadata may be versioned. |

## Generator provenance

- Implementation: `src/ParallelInferenceResearch/Dataset/` (WP1), specification in [DATASET_SPECIFICATION.md](DATASET_SPECIFICATION.md).
- Generated via: `dotnet run --project src/ParallelInferenceResearch -- --generate-dataset --sample-count 256 --out-dir results/datasets --dataset pilot-256.bin`
- **GeneratorCommit:** not recorded. WP1 source was uncommitted at generation time; no generator git commit hash is invented here.
- Working-tree baseline at generation: repository `HEAD` `2816695` plus uncommitted WP1/docs changes.

## Verification results

Performed after generation (fail closed; no silent repair):

| Check | Result |
|---|---|
| Exact file length 154140672 | PASS |
| Sample/tensor dimensions (256 × 3 × 224 × 224) | PASS |
| Sidecar present and deserializable | PASS |
| Independent SHA-256 matches sidecar | PASS |
| `LoadAndVerifyMetadata` | PASS |
| `FlatFloat32Dataset.Load` | PASS |
| All values finite | PASS |
| All values in `[-2, 2)` (observed min=-2, max≈1.9999998) | PASS |
| First and last samples readable (length 150528 each) | PASS |
| Second temporary Pilot-256 bitwise-identical + same SHA-256 | PASS |
| Temporary duplicate removed after verification | PASS |
| Binary ignored by Git | PASS (`gitignore: results/datasets/**/*.bin`) |

## Explicit non-claims

- Pilot-256 is **not** the official final dataset unless final `N` is later frozen at 256 under the approved N-selection procedure.
- Successful generation is **not** performance evidence and must not enter paired Speedup aggregation.
- Sequential duration estimation (WP3) and N-selection (WP4) remain unauthorized until separately approved.
