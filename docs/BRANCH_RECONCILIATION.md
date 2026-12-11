# AnyApp branch reconciliation

**Audit date:** 2026-12-11  
**Active source branch:** `development`  
**Development head used for the latest branch comparisons:** `ced0207bd3e9de25466e4f24bd9e6d50dde6a724`  
**Canonical branch policy:** exactly `master` and `development`.

## Live inventory

The live remote inventory contains four branches:

| Branch | Comparison with `development` | Related work | Current disposition |
|---|---:|---|---|
| `development` | baseline | Active implementation | Canonical active-work branch |
| `master` | 66 ahead / 782 behind; diverged | Released baseline, release workflow, Sith policy and historical host/branding assets | Canonical immutable baseline; preserve without merge/reset |
| `fix/bridge-origin-allowlist` | 8 ahead / 236 behind; diverged | Draft PR [#61](https://github.com/TrentBest/AnyApp/pull/61) | **READY FOR OWNER DELETION** — implementation, protocol documentation, and tests are superseded by the more complete current `development` implementation |
| `integration/ciai-repository-contract` | 3 ahead / 208 behind; diverged | Draft PR [#63](https://github.com/TrentBest/AnyApp/pull/63) | **READY FOR OWNER DELETION** — its v1 manifest and caller workflow are superseded by the current v2 repository contract and Pages-integrated CiAi contract; optional badge-only edits were not adopted |

Comparisons use the development head above. The two noncanonical branches remain open draft PR heads; no automated deletion or PR closure has been performed. The latest source/CI evidence below is tied to the earlier verified documentation baseline; the later changes in this audit are documentation-only.

## Full delta review

### Bridge-origin hardening — PR #61

The feature branch's three changed files were reviewed against current `development`:

- `AnyAppWebBridge.cs`: development contains explicit exact-origin allowlisting, normalized CORS echo, `Vary: Origin`, and rejection before CORS grants. The current implementation also includes the stronger request-body bound and WebSocket envelope validation paths.
- `docs/WEBAPP_BRIDGE_PROTOCOL.md`: development documents the allowlist and CORS behavior plus the bounded HTTP/WebSocket protocol contract.
- `AnyAppWebBridgeTests.cs`: development contains the PR's origin/CORS coverage and additional body-limit and WebSocket validation tests.

The feature's security value is preserved in development; the branch adds no remaining implementation or test capability needed for the active source line.

### CiAi repository-contract adoption — PR #63

The integration branch is older than the current contract:

- Its `ciai.repository.v1` manifest is superseded by development's `ciai.repository.v2` manifest, which describes the current badge metadata, dependency capabilities, and repository relationships.
- Its standalone `ciai-repository.yml` caller is not required: `pages.yml` already invokes the pinned CiAi contract workflow as a required job before deployment.
- Its proposed CiAi pin (`2d66e8b432be0ba5cf83c7108f259f3bce672e64`) is not the current Pages contract pin; development's Pages workflow uses the separately pinned `ciai-contracts.yml` at `e46c2b22676fcf0f04e6b832931d4f5ae4d92509`.
- The remaining README/theory changes are badge presentation markers only and are not required for contract validation. They were not copied because the current repository manifest and Pages contract are already validated.

No unique functional contract from this branch is required by the current development implementation.

### Master preservation

`master` remains substantially divergent (66 commits ahead and 782 behind). Its unique history includes the Windows release workflow, Sith policy workflow/assets, semantic exchange, and earlier README/landing-page material. This is not a candidate for wholesale merge or reset. Keep the released baseline untouched.

## Exact-head evidence

For development commit [`0adba5c19c238dbdea6eb552230d70e222f41e64`](https://github.com/TrentBest/AnyApp/commit/0adba5c19c238dbdea6eb552230d70e222f41e64):

- Windows .NET run [#48883294725](https://github.com/TrentBest/AnyApp/actions/runs/48883294725): passed.
- CiAi evidence run [#48883294615](https://github.com/TrentBest/AnyApp/actions/runs/48883294615): passed.
- Pages run [#48883295234](https://github.com/TrentBest/AnyApp/actions/runs/48883295234): static experience build and CiAi repository/progress contract validation passed. The publication gate and deploy jobs were skipped because this was a push-triggered validation run; the workflow requires an explicitly authorized manual dispatch with `deploy=true` to enter publication.
- Sith Policy run [#48883294795](https://github.com/TrentBest/AnyApp/actions/runs/48883294795): failed the expected exact-two-branches check because the live inventory still contains four branches.

The Pages artifact is validated, not publicly deployed. The workflow's deployment path remains owner-authorized and separately gated by the canonical branch pair.

## Owner actions and safety

**READY FOR OWNER DELETION — after review of this record:**

- `TrentBest/AnyApp:fix/bridge-origin-allowlist`
- `TrentBest/AnyApp:integration/ciai-repository-contract`

Preserve `master` and `development`. The repository owner performs any branch deletion and any related PR closure manually. No branch deletion, PR closure, merge, force-push, release, package publication, or Pages deployment was performed in this audit. Re-run the live branch inventory and Sith check after owner cleanup; only the exact two-branch result restores policy compliance.
