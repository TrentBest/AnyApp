# AnyApp branch reconciliation

**Audit date:** 2026-12-11  
**Active source branch:** `development`  
**Development head verified:** `bb8e975321683a210e33b3d89a66645cf7abd9a3`  
**Canonical branch policy:** exactly `master` and `development`.

## Live inventory

The remote branch search returned four branches:

| Branch | Comparison with `development` | Related work | Disposition |
|---|---:|---|---|
| `development` | baseline | Active implementation | Canonical active-work branch |
| `master` | 66 ahead / 771 behind; diverged | Released baseline, release workflow, Sith policy and historical host/branding assets | Canonical immutable baseline; do not rewrite or merge histories wholesale |
| `fix/bridge-origin-allowlist` | 8 ahead / 225 behind; diverged | Draft PR [#61](https://github.com/TrentBest/AnyApp/pull/61); `AnyAppWebBridge.cs`, bridge protocol documentation, and bridge tests | Preserve pending delta review; not deletion-ready |
| `integration/ciai-repository-contract` | 3 ahead / 197 behind; diverged | Draft PR [#63](https://github.com/TrentBest/AnyApp/pull/63); CiAi repository contract workflow and manifest/documentation changes | Preserve pending PR disposition; not deletion-ready |

The comparisons were made against the live `development` ref at the audit head above. Branches are intentionally not treated as deletion candidates solely because they are stale or cause the exact-two-branches gate to fail.

## Findings

### Bridge-origin hardening — PR #61

The feature branch contains changes to the bridge implementation, its protocol documentation, and tests. Current `development` already has explicit origin allowlisting, rejects malformed/non-origin values, echoes only the normalized allowed origin, and emits `Vary: Origin`; its tests cover exact-origin matching and wildcard rejection. The branch's remaining delta still requires a complete source/test comparison before it can be called superseded. Keep the branch and draft PR until that review is complete.

### CiAi repository-contract adoption — PR #63

Current `development` already contains `.ciai/repository.json`. Its Pages workflow invokes pinned CiAi contract validation and separately requires the canonical branch pair before deployment. The integration branch's separate `ciai-repository.yml` caller is therefore not assumed to be required or safe to copy forward. PR #63 remains an open draft and must receive an explicit review/disposition; do not delete its branch as a shortcut.

### Master preservation

`master` is substantially divergent from `development` (66 commits ahead and 771 behind in the live compare). Its unique history includes the Windows release workflow, Sith policy workflow/assets, semantic exchange, and earlier README/landing-page material. This is not a candidate for a wholesale merge or reset. Keep the released baseline untouched.

## Exact-head evidence

- Development commit: [`bb8e975321683a210e33b3d89a66645cf7abd9a3`](https://github.com/TrentBest/AnyApp/commit/bb8e975321683a210e33b3d89a66645cf7abd9a3).
- Windows .NET run [#48480926573](https://github.com/TrentBest/AnyApp/actions/runs/48480926573): successful source-mode restore/build/test, Windows x64 self-contained single-file publish, and artifact upload.
- Pages run [#48480926716](https://github.com/TrentBest/AnyApp/actions/runs/48480926716): static experience validation and exact-revision Windows download packaging succeeded. The canonical-branch publication gate and deploy job were skipped because the repository has four branches. This is a validated artifact, not a public deployment.
- Sith run [#48480926519](https://github.com/TrentBest/AnyApp/actions/runs/48480926519): failed the expected exact-two-branches policy check.

## Owner actions and safety

**No branch is certified READY FOR OWNER DELETION.** The two noncanonical branches remain attached to open draft PRs and contain work whose final disposition has not been completed.

- Preserve `master` and `development`.
- Do not delete branches, close PRs, merge, force-push, retarget PRs, release, sign, publish packages, or deploy as part of this audit.
- The repository owner performs any eventual branch deletion after reviewing the preserved work.
- Re-run the live branch inventory and exact-head policy check after any owner action; only the exact two-branch result restores Sith compliance.
