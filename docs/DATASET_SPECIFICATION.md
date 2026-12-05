# Dataset Specification

This page records the approved synthetic dataset format and generator for the research protocol. It does **not** claim that Pilot-256 or any official dataset has been generated.

Related: [Milestone 2 execution plan](MILESTONE2_EXECUTION_PLAN.md), [research protocol](RESEARCH_PROTOCOL.md).

## Generator

| Item | Approved value |
|---|---|
| PRNG | PCG-XSH-RR 32 (`pcg32_random_r`) |
| State | unsigned 64-bit |
| Multiplier | `6364136223846793005` |
| InitState / seed | `20261127` |
| InitSequence | `54` |
| Increment | `(InitSequence << 1) \| 1` (= `109`) |
| Arithmetic | unchecked integer arithmetic in C# |
| Forbidden | `System.Random` or any other PRNG variant |

### Initialization order

1. `state ← 0`
2. `increment ← (InitSequence << 1) | 1`
3. Generate one PRNG output (discard)
4. `state ← state + InitState`
5. Generate one more PRNG output (discard)

### Output step (XSH-RR)

Using pre-advance state `oldstate`:

1. `state ← oldstate * Multiplier + increment`
2. `xorshifted ← ((oldstate >> 18) ^ oldstate) >> 27` (uint32)
3. `rot ← oldstate >> 59` (uint32)
4. return `(xorshifted >> rot) | (xorshifted << ((-(int)rot) & 31))`

### Float32 mapping (exact order)

For each uint32 output `r`:

```text
uint mantissa = r >> 8;
float u = mantissa * (1.0f / 16777216.0f);
float x = (u * 4.0f) - 2.0f;
```

IEEE-754 binary32. Range `[-2, 2)`. Do not rearrange the operations.

## Binary layout

| Item | Value |
|---|---|
| Element type | IEEE-754 `float32` |
| Byte order | little-endian |
| Layout | sample-major contiguous NCHW |
| Per-sample shape | `[3, 224, 224]` |
| Elements per sample | `150528` |
| PRNG draws per sample | `150528` |
| Sample indices | `0 .. N-1` |
| Generation | always from sample zero with the same seed/rules |
| Prefix identity | first 256 samples of any larger file are bitwise identical to Pilot-256 |

File byte length: `sampleCount × 150528 × 4`.

Identity: SHA-256 of the **exact complete on-disk binary file bytes**.

## Sidecar metadata

Alongside `<name>.bin`, write `<name>.meta.json` containing at least:

- `schemaVersion`, `generatedUtc`
- `sampleCount`, `channels`, `height`, `width`, `elementsPerSample`
- `dataSeed`, `initSequence`, `prngAlgorithm`, `prngMultiplier`, `incrementFormula`
- `floatMapping`
- `byteOrder`, `binaryFormat`, `binaryFile`
- `expectedByteLength`, `datasetSha256`

## Storage

Binary `.bin` files are stored under a Git-ignored path (see repository `.gitignore` for `results/datasets/**/*.bin`). Sidecars and specifications may be versioned. Do not commit large dataset binaries.

## Implementation

Source:

- `src/ParallelInferenceResearch/Dataset/Pcg32XshRr.cs`
- `src/ParallelInferenceResearch/Dataset/ApprovedFloatMapping.cs`
- `src/ParallelInferenceResearch/Dataset/DeterministicNchwDatasetGenerator.cs`
- `src/ParallelInferenceResearch/Dataset/DatasetMetadata.cs`

Loader for existing files remains `Model/FlatFloat32Dataset.cs`.
