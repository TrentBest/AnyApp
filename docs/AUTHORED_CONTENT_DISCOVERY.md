# Authored content discovery host adapter

**Status:** concrete exact-revision source reader and deterministic host-side integration proof. This is not yet an LLM tool, user-facing search surface, or live production query endpoint.

## Ownership

- Experiences owns the authored corpus, stable content IDs, metadata, visibility, snapshot semantics, bounded search, and exact-revision retrieval contract.
- AnyApp owns the host-side source reader, caller/session authorization, and any future LLM-facing orchestration.
- MicroBundleRepository remains responsible for immutable artifact delivery and byte verification.
- FSM_COS remains responsible for dependency closure and composition.

The content-query lane is independent of Experience/provider discovery. A content result does not prove that an Experience manifest is published or that a MicroBundle is available, compatible, verified, or executable.

## Exact-revision reader

`GitHubRawAuthoredContentRevisionReader` implements Experiences' `IAuthoredContentRevisionReader` for the public `TrentBest/TheSingularityWorkshop.Experiences` repository.

- Every request includes the exact 40-character commit SHA supplied by the curated source entry.
- Only safe repository-relative paths are accepted; absolute paths, traversal segments, backslashes, query/fragment delimiters, and control characters are rejected.
- HTTP 404 returns `null`, allowing the source adapter to fail the complete load as revision-unavailable. Other unsuccessful HTTP responses propagate as failures.
- Content is streamed with a 1 MiB maximum and decoded as strict UTF-8.
- The caller supplies and owns the `HttpClient`; this adapter does not accept arbitrary repository URLs or credentials.
- The reader does not fall forward to a branch, tag, or current revision.

The reader intentionally supports this public repository only. It does not grant access to private/restricted documents. AnyApp must authorize the caller before disclosing a catalog or retrieved content; the current curated Exploratorium entries are public.

## First curated corpus

The source contract currently admits four authored documents:

- `experiences/EXPERIENCE_DIRECTORY.md`
- `experiences/SingularityExploratorium/README.md`
- `experiences/DominoStudio/README.md`
- `experiences/MarbleRun/README.md`

The host supplies one exact commit SHA for the set. This creates a coherent repository snapshot, not per-file last-touch provenance. The current reader and tests prove the path/revision transport and the source adapter's bounded query → exact-revision retrieval behavior using deterministic HTTP fixtures. They do not claim that CI has made a live request to GitHub or that a production catalog is already exposed to users.

## Example

```csharp
using var httpClient = new HttpClient();
var reader = new GitHubRawAuthoredContentRevisionReader(httpClient);
var source = CuratedAuthoredContentSource.CreateExploratorium(exactExperiencesCommitSha);
var catalog = await source.LoadAsync(reader, cancellationToken);

var page = catalog.Search(new AuthoredContentSearchRequest("gravity"));
var selected = page.Items.Single();
var retrieved = catalog.Retrieve(selected.ContentId, selected.SourceRevision);
```

The example omits host authorization intentionally: authorization is a mandatory caller responsibility, not a catalog query parameter or credential.

## Remaining gates

- Bind the exact source snapshot revision to the host's trusted source-selection/provenance flow rather than guessing or silently following `development`.
- Add the authorization-aware AnyApp service/API and bounded LLM tool only after the caller/session scope is explicit.
- Derive per-file last-touch provenance only when the owning source can provide that evidence; do not mislabel the shared snapshot commit.
- Keep Experience/provider discovery separate and report no production provider registrations until authored declarations exist.
- Run and pass the exact-head AnyApp .NET and Pages workflows before treating this adapter as validated.
