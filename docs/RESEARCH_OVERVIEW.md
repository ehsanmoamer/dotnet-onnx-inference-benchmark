# Research Overview

Research title: Comparative Performance Evaluation of Sequential, Concurrent, and Batch-Based CPU Inference Strategies Using ONNX Runtime and .NET.

This document states the research problem and the questions the study is designed to answer. It does not report experimental findings. No hypothesis in this overview has been tested.

Related pages: [protocol](RESEARCH_PROTOCOL.md), [environment](EXPERIMENTAL_ENVIRONMENT.md), [milestones](MILESTONES.md), [references](REFERENCES.md).

## 1. Background and motivation

A CPU inference call can be arranged in more than one way. A program can submit one sample at a time, submit independent samples from several workers, or group samples into a Batch and make one call for the group. These choices are different from the thread settings inside ONNX Runtime.

ONNX Runtime can also parallelize work inside one operator (intra-op threads) and, in parallel execution mode, across operators (inter-op threads). If those controls are left at their defaults, a single call may already use many cores. A later comparison of request-level workers would then mix two kinds of parallelism. The study fixes the runtime threading so that the strategy under test is the one that changes.

The development computer is a mobile processor with Performance-cores and Efficient-cores. That fact motivates careful description of worker counts. It does not, by itself, identify which core runs which worker. The Windows thread pool places `Task` work items, and this study does not pin threads to cores.

## 2. Research problem

For one fixed ONNX model, one fixed CPU session configuration, and one fixed set of inputs, how do Sequential execution, Concurrent execution, and Batch execution change the time required to finish the workload?

The problem is an execution-strategy question. It is not a question about training, model accuracy, or which network architecture is more accurate.

## 3. Research objective

Measure, under a written protocol, the wall-clock time and Throughput of three strategies on the same samples:

- Sequential inference.
- Concurrent inference at 2, 4, and 8 request-level workers.
- Batch inference at batch sizes 1, 8, 16, and 32, with one caller.

Speedup is defined against the Sequential run from the same repetition. That comparison has not been executed.

## 4. Research questions

These are questions. They are not results.

1. Relative to Sequential execution, how do 2, 4, and 8 request-level workers change total elapsed time and Throughput when each inference call remains single-threaded inside the runtime?
2. Relative to Sequential execution, how do batch sizes 8, 16, and 32 change total elapsed time and Throughput when one caller performs the work?
3. How close is the batch-size-1 path to the Sequential path when both process one sample per call?
4. Do the strategies produce outputs that agree closely enough for the comparison to be accepted, under a numerical tolerance policy that is still open?

A plausible expectation is that more workers or a larger Batch can reduce total time, and that the gain may level off. That expectation is a hypothesis. The repository contains no measurement that confirms or rejects it.

## 5. Experimental comparison scope

The approved comparison uses one model, ONNX Model Zoo ResNet-18 v1, on the CPU execution provider, with one shared `InferenceSession`. The Dynamic Batch dimension of that model was checked in Milestone 1. The eight scenarios, the dataset rules, and the measurement boundary are specified in the [research protocol](RESEARCH_PROTOCOL.md).

Milestone 1 has shown only that batch sizes 1 and 8 can execute and return finite outputs of the expected rank and width. That check used a separate functional input generator. It is not the benchmark.

## 6. Expected academic contribution

The intended contribution is a small, documented comparison in which the strategy is the factor that changes and the runtime threading, model, inputs, and measurement boundary stay fixed. The contribution also includes a public record of what was completed, what remains planned, and which decisions are still open.

That contribution does not exist yet. The protocol is written. The benchmark program is not.

## 7. Scope boundaries and limitations

Inside the initial study:

- One model and native Windows execution.
- CPU execution only.
- Intra-op threads and inter-op threads fixed at 1, and execution mode fixed at `ORT_SEQUENTIAL`.
- Eight scenarios, listed in the protocol.
- A synthetic dataset whose PRNG (PCG-XSH-RR 32) and float mapping are approved; generator implementation remains Milestone 2 work (see [MILESTONE2_EXECUTION_PLAN.md](MILESTONE2_EXECUTION_PLAN.md)).
- Five official repetitions after a pilot chooses the sample count.

Outside the initial study:

- Hybrid execution that combines multiple workers with batches.
- Intra-op or inter-op scaling studies.
- Additional models, GPU execution, Docker, and WSL.
- Arrival-time workloads and percentile latency as primary metrics.
- Core affinity and forced changes to turbo behavior.

Further limits:

- Eight workers means eight request-level workers. The study does not claim that those workers run on particular Performance-cores or Efficient-cores.
- A fixed preparation interval before timing does not prove that the processor has reached a stable temperature or frequency.
- No official benchmark number will be reported until the numerical tolerance policy is decided. Functional success, dataset determinism, and numerical agreement across strategies are different requirements.
