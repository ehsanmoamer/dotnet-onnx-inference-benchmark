# Milestones

This page states what is finished and what is only planned. Planned work is not a result.

The approved initial commit for Milestone 1 is [`b987c05`](https://github.com/ehsanmoamer/dotnet-onnx-inference-benchmark/commit/b987c0599923115fb22307fa0b4e83aea671bd75) (`b987c0599923115fb22307fa0b4e83aea671bd75`), message `Milestone 1: Verify ONNX Runtime ResNet-18`.

Related pages: [overview](RESEARCH_OVERVIEW.md), [protocol](RESEARCH_PROTOCOL.md), [environment](EXPERIMENTAL_ENVIRONMENT.md).

## Milestone 1 — session and model verification

Status: **completed and approved.**

Completed work:

- .NET 10 console project and pinned SDK.
- Acquisition of ONNX Model Zoo `resnet18-v1-7.onnx`, with size and SHA-256 checked against the Model Zoo Git LFS object.
- CPU session configuration: `ORT_SEQUENTIAL`, intra-op threads 1, inter-op threads 1, `ORT_ENABLE_ALL`.
- Interface validation before inference: one input and one output, both float32 tensors, input compatible with `[N, 3, 224, 224]`, output compatible with `[N, 1000]`, and a dynamic batch axis on both.
- Batch size 1 inference: output shape `[1, 1000]`, all values finite. Result: PASS.
- Batch size 8 inference: output shape `[8, 1000]`, all values finite. Result: PASS.

These checks used a functional input generator inside the program. They did not create the official dataset and did not time a benchmark.

## Later milestones

The following items follow the approved roadmap. None of them is started, and none is complete.

### Milestone 2 — fixed dataset

Specify the pseudorandom algorithm that the protocol requires, generate the deterministic NCHW dataset, and show that the same seed and rules reproduce the same bytes. The 256-sample file used to estimate duration is only a pilot file. The official file is generated again after the final `N` is chosen.

### Milestone 3 — Sequential baseline

Implement S1 with the measurement boundary in the [protocol](RESEARCH_PROTOCOL.md). Model loading and dataset loading stay outside the timed region. Argmax stays outside the timed region.

### Milestone 4 — Concurrent execution

Implement C2, C4, and C8 on the shared `InferenceSession`, with private buffers and `Task.Run` / `Task.WaitAll` inside the timed region. C8 is eight request-level workers, not a core-placement claim.

### Milestone 5 — Batch execution

Implement B1, B8, B16, and B32 on one Batch path, including batch preparation in the timed region.

### Milestone 6 — records

Write raw rows immediately after each scenario, then derive paired Speedup and summaries without editing the raw rows. Randomize scenario order. Refuse an official run when the machine is not on AC power.

### Milestone 7 — pilot and official repetitions

Apply the sample-count rules, including the stop conditions when `T256` is above 20 seconds or when 1024 samples are still predicted to finish in under 10 seconds. Run five official repetitions only after the tolerance policy below is closed.

## Supporting work: output correctness infrastructure

Supporting validity components (B1 reference store, deferred validation pool, `OutputCopyGuard`, paired Speedup gating, calibration helpers) are implemented in source as described in [OUTPUT_CORRECTNESS.md](OUTPUT_CORRECTNESS.md). This is **not** a new milestone and **not** completion of Milestones 2–7.

## Open item: numerical tolerance

Exact `atol` / `rtol` values are not approved.

Calibration must be performed and frozen before official benchmarking. Official benchmark tables will not be published until that decision is written into the protocol and applied unchanged to the official repetitions. Argmax agreement is a diagnostic, not a substitute for that decision.

Dataset generation and Milestone 1's finite-output checks do not close this item.
