# AnyApp branch reconciliation

**Audit date:** 2026-12-15  
**Active source branch:** `development`  
**Canonical branch policy:** exactly `master` and `development`.

## Canonical inventory and temporary review branch

The live remote inventory was checked before this documentation-only topic branch was created. At that audit point it contained exactly the canonical pair:

| Branch | Current disposition |
|---|---|
| `development` | Canonical active-work branch and source of truth. |
| `master` | Canonical released baseline; preserve without merge, reset, or force-push. |

This pull request subsequently introduced one temporary review branch:

- `work/anyapp-live-branch-audit` — this documentation-only change, associated with [PR #71](https://github.com/TrentBest/AnyApp/pull/71).

A second live inventory after opening the PR returned `development`, `master`, and this temporary topic branch. Therefore the canonical pair is intact, but the repository does **not** currently have exactly two branch refs while PR #71's head exists. The temporary branch is a known, intentional review ref—not an untracked or unexplained branch.

## Historical reconciliation

The previous audit on 2026-12-11 recorded two older noncanonical branches:

- `fix/bridge-origin-allowlist`, associated with draft PR [#61](https://github.com/TrentBest/AnyApp/pull/61).
- `integration/ciai-repository-contract`, associated with draft PR [#63](https://github.com/TrentBest/AnyApp/pull/63).

Neither branch appears in the current live inventory. Their implementation deltas had already been reviewed against `development` in the previous audit; this does not imply that the associated pull requests were merged.

The earlier audit also established why `master` must remain untouched: it has substantial divergent history and contains the released baseline and historical release/policy assets. It is not a candidate for wholesale merge or reset.

## Evidence freshness

The checked-in generated file [assets/sith-policy.json](../assets/sith-policy.json) is a historical snapshot from 2026-12-05 and still records the former four-branch inventory. It must not be presented as the current live result.

The Sith workflow [sith-policy.yml](../.github/workflows/sith-policy.yml) evaluates pushes, branch deletions, scheduled runs, and manual dispatches. Its next successful evaluation should refresh the generated JSON/SVG evidence from GitHub's live branch API. The temporary PR #71 branch will correctly make the exact-two-branch policy non-compliant until its review lifecycle is complete and the branch is removed by the repository owner.

## Safety and owner boundaries

- Preserve `development` and `master`.
- Keep PR #71 draft and review-only; it changes only this audit document.
- The repository owner performs any branch deletion and related PR closure manually. Do not delete this or any other branch through automation.
- Do not merge, force-push, release, publish packages, or deploy Pages as part of this audit.
- Public Pages deployment remains a separate owner-authorized workflow-dispatch action with `deploy=true`; a successful static artifact build is not a deployment.
- After the owner completes the review lifecycle for PR #71, recheck the live branch inventory and generated Sith evidence.
