# AnyApp GPU Compute Host Capability

**Status:** architecture and implementation plan; no general-purpose GPU compute backend is currently implemented or claimed.  
**Owner:** AnyApp host integration, coordinated with the owner of the eventual portable compute contract.  
**Tracking:** [AnyApp #66 — permissioned GPU compute for local SFX workloads](https://github.com/TrentBest/AnyApp/issues/66).  
**Sound domain coordination:** [Experiences #72 — Sound Experience and proposed SingularitySFX implementation home](https://github.com/TrentBest/TheSingularityWorkshop.Experiences/issues/72).

## 1. Purpose

AnyApp will expose general-purpose GPU compute as an optional native host capability. The first motivating consumer is SFX Studio, entered locally from CreatorNetwork's **Power locally** path.

This capability is distinct from GPU rendering. Renderer/Visualize turns observer-relative frame data into visual output. General-purpose compute executes bounded data-parallel operations over typed input and output buffers. A graphics API may expose both, and a device may be shared, but their contracts, permission grants, lifecycles, diagnostics, and benchmarks remain distinct.

The current product/domain anchor is the [Experiences Sound workstream](https://github.com/TrentBest/TheSingularityWorkshop.Experiences/issues/72), which identifies a future Sound Experience and proposed SingularitySFX implementation home. Experiences owns authored instrument/source/room semantics; the proposed SingularitySFX engine owns sample generation and DSP; FSM_UserIO owns capture-source lifecycle; Physics owns validated acoustic observations. AnyApp supplies the local native host and compute permission boundary. This document does not relocate the audio engine into AnyApp or assume that SingularitySFX already exists.

The objective is not merely to detect a GPU or load a graphics library. The objective is to dispatch real work to a native GPU, verify the result, and show when that work is beneficial compared with the CPU.

## 2. Ownership and data flow

```text
Experience manifest
       |
       v
AnyApp host policy
  |  capability declaration
  |  user consent / grant
  |  resource and time budgets
  |  backend selection / fallback
       |
       v
Portable compute operation contract
       |
       +----------------------+
       |                      |
       v                      v
CPU reference provider   Native GPU provider
       |                      |
       +----------+-----------+
                  |
                  v
       typed result + diagnostics
                  |
                  v
          SFX Studio Experience
```

- **Experiences / SFX Studio:** declares which bounded operations it needs and consumes typed results. It does not own host authorization or receive unrestricted native device handles.
- **AnyApp:** owns native device discovery, user-visible grants, policy, resource limits, provider selection, fallback, cancellation, diagnostics, and provider lifetime.
- **Portable compute contract:** owns operation identities, input/output schemas, versioning, numeric semantics, and provider-neutral result/error shapes. Its repository owner must be agreed before introducing a public shared API.
- **CPU provider:** establishes the reference behavior and keeps supported work usable when GPU access is unavailable, denied, unsupported, or slower.
- **Native GPU provider:** owns API-specific device/context/buffer/dispatch/synchronization/readback and safe resource disposal. Vendor/API objects remain behind the provider.
- **FSM_COS / FSM_Execution:** retain composition and execution-lifecycle ownership. AnyApp must not create a parallel composition engine or scheduler.

## 3. Capability declaration is not permission

An Experience manifest may declare a request such as a versioned audio-transform operation. That declaration is descriptive input, not a grant.

AnyApp resolves the request against:
1. the operations implemented by installed providers;
2. the current host, device, driver, runtime, and feature support;
3. policy limits and compatibility;
4. the user's explicit permission for this Experience/session.

The UI must distinguish **requested**, **available**, **granted**, **selected**, **fallback**, and **denied** states. Revoking a grant prevents subsequent work and cancels or safely drains in-flight work according to the operation contract.

Compute permission is independent from:
- GPU rendering;
- microphone and audio-device access;
- filesystem/project access;
- network access;
- CreatorNetwork upload or publication.

A user may grant local compute while denying microphone, network, or publishing access.

## 4. Least-privilege operation model

The first implementation should expose a finite registry of reviewed operations, not arbitrary user-supplied kernels or native code.

A conceptual operation request includes:
- stable operation ID and contract version;
- typed input descriptors and immutable input data;
- bounded dimensions/counts and numeric format;
- requested quality/precision and deadline class where relevant;
- cancellation token and resource budget;
- correlation ID for diagnostics and benchmark attribution.

A result includes:
- typed output data and schema/version;
- completion status and structured failure information;
- selected provider/backend and device identity when applicable;
- whether CPU fallback was used and why;
- timing fields with explicit definitions (host preparation, transfer, dispatch submission, GPU execution if genuinely measurable, readback, and end-to-end elapsed time).

These are conceptual fields, not public C# types. Final names and exact schemas belong to the shared contract owner.

Validate every descriptor before allocation or dispatch. Bound input bytes, output bytes, dimensions, workgroups/dispatch count, execution duration, concurrency, and retained memory. Reject overflow, unsupported formats, malformed data, and requests exceeding policy. A workload must not be able to allocate unbounded GPU memory or monopolize the host.

## 5. CPU reference, GPU provider, and fallback

The CPU implementation is the executable semantic reference. It is not a second unrelated algorithm with looser behavior.

For each supported operation:
1. define numeric semantics and tolerances;
2. implement and test the CPU reference;
3. test malformed and boundary inputs;
4. implement the GPU provider against the same input/output contract;
5. compare output against the reference across deterministic fixtures and randomized bounded cases;
6. record the tolerance and any expected precision differences.

Provider selection is workload-aware. A GPU path may be slower for small buffers because setup, transfer, synchronization, and readback dominate. AnyApp should choose CPU when it is faster, when a deadline would be missed, when the device lacks a required feature, or when GPU permission is absent. The selected path and fallback reason must be visible.

GPU failure must not silently return incomplete or stale output. Device loss, initialization failure, cancellation, timeout, and failed readback produce explicit outcomes; CPU retry is allowed only when the operation is safe to retry and the input identity remains pinned.

## 6. SFX Studio workload sequence

The first benchmark candidates are:

### Batched FFT / STFT

Useful for spectral analysis and transforms across many clips/windows. Batch size matters: a single short FFT may remain CPU work, while large independent batches can amortize GPU setup and transfers.

### Convolution

Useful for applying impulse responses and other filter workloads. Compare direct and partitioned convolution where appropriate; long convolution can expose parallel work, but latency and transfer costs must remain in the measurement.

### Additional candidates

Batch resampling, filter-bank operations, and offline rendering may be evaluated after the first two. Real-time audio callbacks are not a GPU dispatch location. GPU work must be scheduled asynchronously in bounded batches, with explicit buffering and latency budgets; the callback must remain predictable and non-blocking.

## 7. Benchmark methodology

Every CPU/GPU comparison must pin:
- exact input fixture identity, size, sample rate, channel count, numeric format, and hash;
- operation and contract version;
- CPU model/runtime and build configuration;
- GPU adapter/device, driver, API/backend, native runtime, and feature set;
- cold initialization and warmed steady-state conditions;
- batch sizes and repetition count;
- output correctness/tolerance;
- CPU preparation, transfer, dispatch, GPU execution (only if measured by a valid timestamp mechanism), synchronization, readback, and end-to-end time;
- memory use and fallback/selection reason.

Report distributions (including median and tail latency), not a single best run. Include small, medium, and large workloads to find the crossover point. Keep real-time latency tests separate from offline throughput tests. A build, adapter enumeration, queue submission, or software adapter is not proof of physical GPU compute.

## 8. Backend strategy

Do not select an API because the rendering path already uses it. Evaluate candidate compute providers against:
- actual Windows x64 support and device coverage;
- compute features and precision;
- native runtime deployment and redistribution;
- binding/runtime maintenance and license notices;
- device loss, cancellation, synchronization, readback, and diagnostics;
- ability to share a physical device safely with rendering without coupling the contracts;
- reproducible correctness and performance on real hardware.

The Visualize repository's current GPU project is a rendering-oriented foundation with API-neutral buffer/device contracts and CPU-side frame/resource planning. Its development documentation explicitly says it has no native provider that enumerates physical hardware and no working native GPU rendering backend. That work may inform adapter engineering, but it does not yet provide the SFX compute operation contract or a verified compute provider.

Keep the compute provider independently replaceable. A backend may share a native API/device with rendering later, but AnyApp must be able to report and authorize compute separately.

## 9. Security and lifecycle

- No browser origin or CreatorNetwork page invokes native compute directly.
- The browser-to-host bridge authenticates and validates the request; AnyApp separately authorizes the requested operation.
- No arbitrary kernel, shader, assembly, native pointer, filesystem path, or shell command is accepted as an operation payload.
- Keep per-Experience and per-session budgets; isolate buffers and outputs between sessions.
- Define cancellation, device-loss handling, grant revocation, disposal, and shutdown.
- Clear or release sensitive audio buffers according to the project's data-retention policy.
- Diagnostics must not leak audio contents or unrelated local files.

## 10. Delivery gates

1. **Contract ownership:** identify the portable contract owner and agree on the operation/result/permission boundary.
2. **CPU reference:** implement one bounded operation and deterministic tests.
3. **Host policy:** implement discovery, request/grant/deny, limits, cancellation, and diagnostics in AnyApp.
4. **GPU proof:** execute one operation on a named physical GPU and verify readback against the CPU reference.
5. **SFX benchmarks:** compare batched FFT and convolution over multiple sizes with end-to-end costs.
6. **Studio integration:** use the capability through a real SFX Studio Experience without granting arbitrary native access.
7. **Hardening:** test device loss, concurrency, revocation, malformed requests, memory limits, fallback, and repeat disposal.

Do not label a gate complete until its source, tests, and required runtime evidence exist.

---

<p align="center"><img src="https://raw.githubusercontent.com/TrentBest/FSM_API/master/Documentation/Branding/TheSingularityWorkshop.png" alt="The Singularity Workshop" width="200" /></p>
