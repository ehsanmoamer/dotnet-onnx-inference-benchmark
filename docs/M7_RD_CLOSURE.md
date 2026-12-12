# Milestone 7 — Closed research decisions (RD-1 … RD-9)

**Status:** Researcher-authorized decision record.  
**Normative home:** decisions below are also recorded in [RESEARCH_PROTOCOL.md](RESEARCH_PROTOCOL.md).  
**Implementation order / gates:** [MILESTONE7_EXECUTION_PLAN.md](MILESTONE7_EXECUTION_PLAN.md).

This file does **not** claim that G4/G5/G6/G8 empirical artifacts exist, that numeric `atol`/`rtol` values are frozen, or that the official campaign is authorized.

## RD-1 — Calibration data and reference procedure

- Frozen N=480 dataset only (normative SHA `a1cbe6ca11473f7479d2a5af40435834435960c87dd5045be1aad6788f156e35`).
- Authoritative B1 reference from that dataset and approved session configuration.
- Sample-level split (complete samples only):
  - Calibration: samples 0–95 (96 samples).
  - Confirmation: samples 96–479 (384 samples).
- Observe all eight scenarios vs B1 on the calibration partition; confirm separately on the untouched confirmation partition.
- All observations/comparisons outside official timed Execute.
- Persist sample ranges, dataset SHA, reference SHA, scenario IDs, and software/configuration provenance.
- Never use WP3 duration observations or official campaign timings for calibration.

## RD-2 — Tolerance-selection policy

- One common `(atol, rtol)` for all eight scenarios.
- Formula unchanged: `|x - r| <= atol + rtol * |r|`.
- No arbitrary safety-factor multiplication; no derivation from official timings.
- Calibration tooling must report max abs/rel (where defined), percentiles, failing-element counts/locations, per-scenario and aggregate results.
- Tooling must not silently freeze or invent numeric tolerances.
- Final numeric pair requires explicit approval and a durable frozen policy before G4 passes.
- Confirmation partition is an independent acceptance test; on failure, stop and investigate — do not auto-enlarge tolerances.

## RD-3 — Near-zero handling

- Formula only. No epsilon floor, denominator clamp, near-zero/denormal exception, or special threshold.
- Relative-difference statistics may be marked undefined where division is undefined; this does not change the comparison formula.

## RD-4 — B1 / calibration order

- Produce and verify authoritative B1 before calibration observations.
- B1 generation is explicit and untimed.
- Runner only loads/verifies B1; never creates/regenerates during preflight or campaign.
- **Authorization note:** closing RD-4 and implementing B1 workflow software do **not** authorize empirical B1 generation. G5 remains blocked until a separate explicit user authorization produces a verified on-disk N=480 reference artifact.

## RD-5 — G6 correctness gate

- Hard pre-campaign gate.
- All eight scenarios must pass the confirmation partition under the frozen common policy.
- Pending/partial/failed/missing/identity-mismatched results do not pass.
- No silent exclusions. Failure blocks G8 and official timing.

## RD-6 — Crash / retry policy

- No automatic resume, partial continuation, or mixing of campaign attempts.
- Crashed/aborted campaign remains incomplete; preserve successfully persisted immutable records.
- Restart requires a new `runId` and a complete new 5×8 campaign.
- Never overwrite earlier Raw records or fabricate missing observations.

## RD-7 — Thermal and power validity

- AC power and Windows Best Performance remain hard preconditions.
- Record available power/environment diagnostics and operator notes.
- Do not invent temperature/clock/throttling thresholds.
- Do not claim quantitative thermal-throttling protection.
- Do not invalidate runs with undocumented thermal rules.

## RD-8 — B1 regeneration

- After G4 freeze or once an official campaign has started, the authoritative B1 reference is immutable for that study.
- No in-place regeneration/replacement.
- If the reference must change: new study identity, explicit authorized regenerate, recalibrate, reconfirm, freeze a new policy before any official campaign; preserve the old reference and evidence.

## RD-9 — Decision and evidence records

- [RESEARCH_PROTOCOL.md](RESEARCH_PROTOCOL.md) is the normative record of approved research rules.
- [MILESTONE7_EXECUTION_PLAN.md](MILESTONE7_EXECUTION_PLAN.md) records implementation order and gate status.
- Calibration evidence, B1 identity, frozen policy, and confirmation reports are separate, immutable, traceable artifacts.
- Every frozen policy must carry `policyId`, numeric values, formula/version, dataset SHA, B1 SHA, calibration procedure identity, and approval evidence.
- Never claim researcher approval unless that approval evidence is explicitly present.
