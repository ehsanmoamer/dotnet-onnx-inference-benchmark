# Experimental Environment

This page separates the computer and software used for development from any experimental measurement. Milestone 1 checked that the model runs. It did not measure Throughput or Speedup.

The processor description below has two sources. Intel's product specification states the core counts. The operating system on the development computer reported the same core and logical-processor counts, the installed memory, and the OS build. None of these figures is an inference result.

Related pages: [overview](RESEARCH_OVERVIEW.md), [protocol](RESEARCH_PROTOCOL.md), [milestones](MILESTONES.md).

## Processor

The development computer has an Intel Core i7-12650H.

Intel's specification for this processor lists:

| Item | Intel product specification |
|---|---|
| Total cores | 10 |
| Performance-cores | 6 |
| Efficient-cores | 4 |
| Threads | 16 |
| Performance-core max turbo | 4.70 GHz |
| Efficient-core max turbo | 3.50 GHz |
| Cache | 24 MB |
| Processor base power | 45 W |
| Maximum turbo power | 115 W |

Source: [Intel Core i7-12650H specifications](https://www.intel.com/content/www/us/en/products/sku/226066/intel-core-i712650h-processor-24m-cache-up-to-4-70-ghz/specifications.html).

The operating system on this computer reported 10 physical cores and 16 logical processors. That matches the Intel counts. The six Performance-cores with Hyper-Threading account for 12 logical processors, and the four Efficient-cores account for 4.

These are specifications. The study does not record which core runs a given worker, and it does not claim that a scenario used a particular mix of Performance-cores and Efficient-cores.

## Memory

The operating system reported 16,868,970,496 bytes of physical memory, approximately 15.7 GiB. That is the installed memory on this computer. It is not the maximum memory listed for the processor, and it is not a measurement of inference memory traffic.

No official run has recorded a working set yet. Future runs may record working set as a diagnostic, as described in the [protocol](RESEARCH_PROTOCOL.md).

## Operating system and runtime

| Item | Observed on the development computer |
|---|---|
| Operating system | Windows 11 Enterprise, version 23H2, build 22631, x64 |
| Execution | Native Windows. Docker and WSL are not part of the initial experiment |
| .NET SDK | 10.0.301 |
| .NET runtime | 10.0.9 |
| ONNX Runtime | 1.32.0, CPU package, assembly informational version `1.32.0+fab30a46491a40f5e4c968b80e8a59acbbb91b53` |

`global.json` pins SDK 10.0.301 and disables roll-forward.

## What was not measured

- No inference elapsed time has been accepted as a benchmark result.
- CPU temperature is not part of the recorded protocol. A standard ACPI thermal-zone reading was not available through the usual management class on this computer, so temperature will not be reported as if it had been logged.
- Per-core frequency during inference was not recorded.
- Power-source state can be observed and is part of the future run record. Milestone 1 did not store a power-source record.
- The Windows performance counter for aggregate processor performance can return a value on this computer. It is not temperature and not a per-core clock. The current protocol does not use it as evidence of thermal stability.

A 60-second Sequential preparation is specified for the future official runs. That step is a fixed prelude. It does not demonstrate a stable thermal or frequency state.
