# AnyApp branch reconciliation

**Audit date:** 2026-12-15  
**Active source branch:** `development`  
**Live branch inventory:** verified through the connected GitHub repository branch search on 2026-12-15.  
**Canonical branch policy:** exactly `master` and `development`.

## Live inventory

The current live remote inventory contains exactly two branches:

| Branch | Current disposition |
|---|---|
| `development` | Canonical active-work branch; all implementation and documentation work targets this branch through reviewed topic branches. |
| `master` | Canonical released baseline; preserve without merge, reset, or force-push. |

No noncanonical branches were returned by the live branch inventory. The repository is therefore back to the required two-branch shape.

## Historical reconciliation

The previous audit on 2026-12-11 recorded two noncanonical branches:

- `fix/bridge-origin-allowlist`, associated with draft PR [#61](https://github.com/TrentBest/AnyApp/pull/61).
- `integration/ciai-repository-contract`, associated with draft PR [#63](https://github.com/TrentBest/AnyApp/pull/63).

The current live inventory no longer contains either branch. Their implementation deltas had already been reviewed against `development` in the previous audit; the current branch inventory is the authoritative evidence that the extra refs are gone. This document does not infer or claim that the associated pull requests were merged.

The earlier audit also established why `master` must remain untouched: it has substantial divergent history and contains the released baseline and historical release/policy assets. It is not a candidate for wholesale merge or reset.

## Evidence freshness

The checked-in generated file [assets/sith-policy.json](../assets/sith-policy.json) is a historical snapshot from 2026-12-05 and still records the former four-branch inventory. It must not be presented as the current live result. The live branch query on 2026-12-15 returned only `development` and `master`.

The Sith workflow [sith-policy.yml](../.github/workflows/sith-policy.yml) is configured to evaluate pushes, branch deletions, scheduled runs, and manual dispatches. Its next successful evaluation should refresh the generated JSON/SVG evidence from GitHub's live branch API. Until that generated evidence is refreshed, distinguish the live inventory result in this audit from the stale checked-in badge snapshot.

## Safety and owner boundaries

- Preserve `development` and `master`.
- Continue implementation on isolated branches based on `development`.
- Do not delete branches, close pull requests, merge, force-push, release, publish packages, or deploy Pages as part of this audit.
- Public Pages deployment remains a separate owner-authorized workflow-dispatch action with `deploy=true`; a successful static artifact build is not a deployment.
- Recheck the live branch inventory and generated Sith evidence after the next Sith workflow evaluation.
