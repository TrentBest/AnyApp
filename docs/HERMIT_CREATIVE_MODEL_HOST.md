# Hermit creative-model host

**Status — 2026-12-15:** the bounded host service, HeadlessAi invoker, environment-based provider factory, dedicated authenticated HTTP route, and deterministic contract tests are implemented on `development`. Hermit has a tested JavaScript transport adapter for the exact wire contract. Hermit's separate development branch now also proves the downstream *deterministic-fixture* path through exact-revision creator review, rights assertion, host authorization, private CreatorNetwork publication, independent retrieval and byte/digest verification. That is not a live-provider end-to-end run. No provider is configured in the current running process, no real provider call has been observed, and the secure desktop-to-browser handoff and durable provider-backed journal remain incomplete.

AnyApp is the trusted local creative host for the first Hermit desktop vertical slice. AnyApp owns local process lifecycle, host configuration, provider selection, request-time credentials, timeout/cancellation, and the authenticated transport boundary. Hermit owns creative orchestration and immutable drafts. HeadlessAi owns provider-neutral model invocation. CreatorNetwork owns creator-facing publication and read-back. StoryBuilder owns canonical narrative identities and continuity.

## Implemented

- `AnyAppCreativeModelHost` validates `hermit.model-generation-request/1`, a non-empty correlation ID, supported purpose (`topic`, `creation`, `reflection`, `revision`), and bounded prompt sizes.
- `HeadlessAiCreativeModelInvoker` adapts an injected `HeadlessAiAgent`, maps normalized text and provider-observed metadata, and captures the provider response status.
- `AnyAppCreativeModelHostFactory.TryCreateFromEnvironment` composes OpenAI Responses, Anthropic Messages, or Gemini generateContent from explicit process environment configuration. `MainWindow` attempts composition only for a validated AnyApp Experience launch and registers the host only when configuration validates.
- The API key is checked for presence at startup but is not retained by the factory; the request-time environment header provider reads it when a generation is invoked.
- `POST /creative/generate` is separate from presentation `/command`. It requires the per-launch `X-AnyApp-Launch-Token` and exact allowed Origin, rejects unknown JSON fields, caps the request body at 64 KiB, limits concurrency to two, and returns bounded sanitized errors.
- Only host-selected profile/adapter/model identity enters provenance. The response includes correlation, text, configured identity, optional provider-reported revision/request ID, response status, and completion time.
- Tests cover host validation, provenance ownership, provider metadata mapping, strict route parsing, cancellation, output bounds, and error boundaries.
- Hermit `src/anyapp-creative-model-host-adapter.js` maps the workflow's `generateText({ purpose, system, prompt, signal })` seam to the exact AnyApp request names and validates the response schema, correlation, output, and provenance. It requires an explicit endpoint/token handoff and never discovers credentials from Pages URLs or browser storage.

## Process configuration

The opt-in factory supports:

- `ANYAPP_HERMIT_PROVIDER`: `openai-responses`, `anthropic-messages`, or `gemini-generate-content`
- `ANYAPP_HERMIT_ENDPOINT`
- `ANYAPP_HERMIT_MODEL`
- `ANYAPP_HERMIT_API_KEY`
- optional `ANYAPP_HERMIT_PROFILE_ID`
- optional `ANYAPP_HERMIT_MAX_OUTPUT_TOKENS`
- `ANYAPP_ALLOWED_ORIGINS`: semicolon-separated exact origins; the Hermit origin must be intentionally included before a browser handoff is enabled.

These values belong in the local AnyApp process environment / host-side secret configuration. Never put an API key in source control, a Pages bundle, URL query, issue comment, or chat. The current process has not supplied a provider profile or credential, so the route correctly remains unavailable (503) until a configured host is registered.

## Not yet proven / remaining

1. A secure explicit AnyApp-to-Hermit browser handoff for the endpoint and per-launch token. The AnyApp launch URI currently supplies the token to the desktop process; it does not yet establish a verified transfer into the Hermit JavaScript session. The Hermit adapter is not wired into the public Pages visitor path.
2. One creator-requested live provider invocation using a locally configured profile and request-time secret.
3. Durable host persistence of the exact immutable draft and each per-stage provenance record. Hermit's journal projection and compare-and-swap port exist, but there is no production durable storage adapter or authenticated owner-scoped integration.
4. Authenticated creator review, separate rights assertion, and explicit host authorization for the exact revision.
5. Private CreatorNetwork publication followed by independent exact-revision and byte/digest read-back. The existing local proof remains deterministic-input and private-only; it is not production audience enforcement.

## Authority boundaries

The generic AnyApp WebBridge command parser remains presentation-only; model generation is a separate route. Browser callers cannot choose provider, profile, model, endpoint, credentials, headers, or output budget. The route's unauthenticated `OPTIONS` path is limited to the exact configured Origin; actual requests require the launch token. No Pages visitor may silently invoke a developer's local model host.

Hermit model output is untrusted creative material. It cannot register capabilities, execute tools, grant rights, accept reviews, authorize publication, or alter StoryBuilder canon. Provider output is not research evidence. StoryBuilder owns canonical scene, beat, destination, and visitor-continuity identities; Hermit consumes exact authored exports and does not mint substitutes.

## First end-to-end acceptance

1. Pass current AnyApp and Hermit CI on the latest development heads.
2. Implement and test the explicit desktop-to-browser handoff, with the exact Hermit Origin allowlisted.
3. Configure a local provider profile/secret and record one real creator-requested provider invocation.
4. Persist the exact draft, per-stage provenance, and revision lineage in host-owned durable storage.
5. Complete authenticated creator review and a separate rights assertion.
6. Re-run the private CreatorNetwork publication/read-back gate using the live-provider-backed, durably persisted exact draft; the deterministic-fixture version is already covered by Hermit's integration proof.
7. Consume StoryBuilder's canonical first-contact scene export and Visualize's browser-frame/backend handoff before claiming a true-3D Pages experience.

A successful Pages build is not a deployment, live-provider proof, or true-3D acceptance. Pages deployment remains behind its manual gate.

## Source references

- [AnyApp host service](../AnyAppCreativeModelHost.cs)
- [HeadlessAi invoker](../HeadlessAiCreativeModelInvoker.cs)
- [Provider factory](../AnyAppCreativeModelHostFactory.cs)
- [Authenticated WebBridge](../AnyAppWebBridge.cs)
- [AnyApp tests](../tests/TheSingularityWorkshop.AnyApp.Tests/)
- [Hermit host adapter](https://github.com/TrentBest/TheSingularityWorkshop.Hermit/blob/development/src/anyapp-creative-model-host-adapter.js)
- [Hermit adapter tests](https://github.com/TrentBest/TheSingularityWorkshop.Hermit/blob/development/tests/anyapp-creative-model-host-adapter.test.mjs)
- [StoryBuilder first-contact scene coordination](https://github.com/TrentBest/StoryBuilder/issues/48)
