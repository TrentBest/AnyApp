<!-- The Singularity Workshop animated moniker -->
<p align="center"><a href="https://github.com/TrentBest"><img src="https://raw.githubusercontent.com/TrentBest/TheSingularityWorkshop.Visualize/development/docs/assets/moniker.svg" alt="The Singularity Workshop animated moniker" width="720" /></a></p>

# AnyApp documentation coverage and standards audit

**Normative standard:** [FSM_COS Workshop Documentation Standard](https://github.com/TrentBest/TheSingularityWorkshop.FSM_COS/blob/master/DOCUMENTATION_STANDARD.md). This page inventories applicability and known gaps; it is not a claim that repository-wide documentation generation or CI enforcement exists.

**Audit basis:** AnyApp development source tree and documentation index at commit d8eaac3f900e6a440ebea16928c9c6de7fe45ee4. Source and tests remain authoritative. Coverage labels describe documentation state, not implementation maturity.

## Reader journey

| Standard element | Current AnyApp evidence | Status |
|---|---|---|
| 00 Identity and Workshop moniker | Root README begins with the animated moniker and AnyApp title; identity is present but not a distinct numbered section. | Partial |
| Money-shot visual | Animated moniker is present; a true live-output hero visual is not yet established as source-derived runtime evidence. | Partial |
| 01 What | README explains AnyApp as the native Workshop host. | Present |
| 02 Why | README explains host/composition separation and platform ownership. | Present |
| 03 How | README includes the manifest → host policy/catalog → FSM_COS → RuntimeAssembly → native presentation flow. | Present |
| 04 See it in a minute | README includes a Windows development launch command and labels it a development proof. | Present |
| 05 Available documentation and theory | README links documentation index, theory, onboarding, CI dependency modes, and focused guides. | Present |
| Deeper learning path | Six source-grounded theory chapters and additional focused guides are indexed. | Present |
| Agent onboarding | Repository-specific onboarding links to the shared FSM_COS standard and defines ownership, verification, and governance. | Present |
| Footer | Canonical Workshop footer image is used in the documentation index and onboarding. | Present |

### README badge audit

The current README has a Sith Policy badge, but it does not yet have the standard compact badge row. The .NET workflow is the meaningful build/test validation workflow; Sith Policy is a separate governance signal. AnyApp does not currently establish a published NuGet package badge or a verified Codecov upload. The MIT license file exists but still contains the template copyright placeholders ([year] [fullname]), so a license badge should not imply that the license metadata is fully curated. Add only source-backed badges; do not manufacture missing measurements.

## Required UML and documentation-view inventory

The FSM_COS standard requires an applicability inventory even when a view is planned, manual, or not applicable. This table is an honest first-pass inventory based on the current repository guide tree and source/test layout; it is not a complete Roslyn declaration scan.

| View family | Applicability | Current coverage | Gap / next gate |
|---|---|---|---|
| Per-type pages and target-centered class neighborhoods | Required for in-scope C# declarations | One explicit UML companion is indexed; no repository-wide per-type inventory is present. | Build a declared-type inventory from source; add purpose/responsibility, members, relationships, packages, tests, and status pages in focused batches. |
| Class/type UML | Required | Partial/manual; docs/UML/ExperiencePublisherUML.md is inventoried. | Inventory every declared class/interface/struct/record/enum/delegate, including nested/generic declarations; distinguish source-derived from authored relationships. |
| Sequence diagrams | Required for important workflows | Partial/manual in architecture and workflow prose; no complete sequence inventory. | Add source-traceable diagrams for startup/composition, input lease lifecycle, observer publication, persistence, and trusted distribution. Include alternatives/failures. |
| Activity/control-flow diagrams | Required for nontrivial algorithms | Partial/manual; some guides explain decisions in prose and flow diagrams. | Cover startup reconciliation, repository materialization, fail-closed validation, and publication gates with branches and exception paths. |
| State/lifecycle diagrams | Required where stateful lifecycles exist | Partial/manual; startup, recording, and input lifecycles are described in focused guides. | Inventory authoritative states, transitions, guards, terminal/invalid transitions, side effects, and transition owners. |
| Use cases | Required for user/agent goals | Partial/manual; issue acceptance criteria and walkthrough guides exist. | Create categorized use-case pages with actor, goal, preconditions, success, alternatives/failures, and evidence. |
| Architecture/component diagrams | Required | Present in README and composition visual; ownership is described across onboarding and domain guides. | Keep diagrams aligned to direct project/package references and allowed dependency direction; mark transitive/unresolved relationships. |
| Deployment/runtime topology | Applicable | Partial/manual; Windows executable, Pages, bridge, and distribution guides exist. | Distinguish local native process, static Pages hosting, browser bridge, repository services, and any future topology; do not imply unimplemented nodes. |
| Data models and data flow/lineage | Required | Partial/manual; manifests, publication provenance, persistence, and semantic payloads have focused guides. | Inventory schema ownership, mutability, serialization, validation, transformations, and source/revision provenance. |
| MicroBundle and manifest views | Required | Partial/manual; portable composition and manifest guides exist; README explains the FSM_COS handoff. | Inventory every locally defined/consumed MicroBundle and each manifest relationship; distinguish AnyApp host policy from FSM_COS RuntimeManifest composition. |
| Requirement/test traceability | Required | Partial; issue acceptance criteria, test project, workflow links, and exact-head evidence are documented. | Maintain explicit requirement → source → test → exact-run mapping for major host capabilities. |
| Decision/constraint records | Required for significant invariants | Partial; constraints are recorded in onboarding, guides, issues, and handoffs. | Consolidate important decisions/invariants and link each to affected source, diagrams, and tests. |

## Evidence and provenance rules

- **Verified** means built/run against a named commit and workflow or an explicitly described manual target.
- **Source-checked** means the source was inspected but not executed.
- **Conceptual/planned** means illustrative direction without implementation proof.
- A source-derived diagram must identify the source revision, scope, analysis method, and unresolved relationships. A runtime-captured diagram must identify the run/target. Human-authored intent must not be presented as compiler-derived fact.
- Reflection does not reconstruct method-body control flow or a complete source call graph. Static structure does not prove runtime execution order.
- Complexity claims require input variables, dominant operations, defensible average/worst-case analysis, allocation/I/O notes, and a distinction between static estimates and measured benchmarks. Unknown bounds must remain unknown pending measurement.
- A folder taxonomy, authored diagram, or green CI badge does not prove repository-wide UML generation or coverage.

## Domain boundary that documentation must preserve

AnyApp owns the native process/window host, host startup policy, native lifecycle, device adapters, and platform presentation. FSM_COS owns composition semantics, dependency closure validation, bounded arbitration, and RuntimeAssembly construction. AnyApp supplies host policy/catalog and consumes the composition result; it must not imply that a manifest alone downloads, verifies, activates, or executes a MicroBundle. Renderer owns observer-relative representation policy; Visualize owns scene/resource realization and backend execution. FSM_UserIO owns platform-neutral semantic interaction contracts, not a camera or device event loop.

The shared first-person path is documented in [Shared first-person host boundary](SHARED-FIRST-PERSON-HOST.md). Its WPF pose proof and Renderer desktop diagnostic must remain explicitly distinguished from live Renderer reevaluation and GPU-produced output until those gates are implemented and verified.

## Maintenance gates

1. Update this inventory whenever a documentation family is added, removed, or reclassified.
2. Add the host-boundary guide and other authoritative guides to [the documentation index](DOCUMENTATION_INDEX.md).
3. Generate the declared-type inventory from the current development tree before claiming per-type/UML completeness.
4. Add source-linked UML companions and use-case pages in bounded batches; preserve stable identities and evidence labels.
5. Add deterministic validation for links, inventory entries, stale generated output, and exact source scope before claiming CI enforcement.
6. Keep docs changes on development; do not publish NuGet, alter master, or delete branches as part of documentation work.

---

<p align="center"><img src="https://raw.githubusercontent.com/TrentBest/FSM_API/master/Documentation/Branding/TheSingularityWorkshop.png" alt="The Singularity Workshop" width="200" /></p>
