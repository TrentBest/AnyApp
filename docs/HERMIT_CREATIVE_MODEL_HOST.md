# Hermit creative-model host

**Status: first bounded host service contract implemented; authenticated transport and live provider composition remain pending.**

AnyApp is the trusted local creative host for the first Hermit desktop vertical slice. AnyApp owns local process lifecycle, host configuration, identity, provider selection, request-time credentials, timeout/cancellation, and the authenticated transport boundary. Hermit owns creative orchestration and immutable drafts. HeadlessAi owns provider-neutral model invocation. CreatorNetwork owns creator-facing publication and read-back. StoryBuilder owns canonical narrative identities and continuity.

## Implemented in this development slice

- `AnyAppCreativeModelHost` validates the versioned Hermit request schema, non-empty correlation ID, supported purpose (`topic`, `creation`, `reflection`, `revision`), and bounded prompt sizes.
- Provider identity is supplied only through host configuration. The request has no provider, profile, model, endpoint, credential, or transport-selection fields.
- `IAnyAppCreativeModelInvoker` is the narrow composition seam; `HeadlessAiCreativeModelInvoker` now implements it by calling an injected `HeadlessAiAgent` and mapping normalized content plus optional provider metadata.
- AnyApp now references HeadlessAi 1.0.0 in package mode and the HeadlessAi development project in repository-source mode, with an explicit source-checkout validation.
- The host applies a bounded timeout, propagates caller cancellation, rejects empty/oversized output, and returns correlation plus host-configured and provider-observed provenance.
- Deterministic tests cover valid provenance, host-owned identity, invalid purpose, oversized input/output, cancellation, and the HeadlessAi invoker's normalized-content/provider-metadata mapping.

## Not yet implemented

- No `IAnyAppCreativeModelInvoker` production adapter is registered.
- No HeadlessAi provider profile or model is selected.
- No credential source is configured or read.
- The service is not yet mounted on `AnyAppWebBridge`; no HTTP/WebSocket route exposes generation.
- No live provider call, durable Hermit provider trace, creator review, rights assertion, or CreatorNetwork publication is claimed.

The existing WebBridge remains a presentation state/command channel. Do not add model-generation commands to its generic presentation command parser. The next integration step is a separately authenticated, explicitly scoped creative route with request/response contract tests, CSRF/origin protection, rate/concurrency bounds, and no secret-bearing response fields.

## First end-to-end acceptance

1. Configure a host-owned HeadlessAi profile and request-time secret provider outside browser-controlled input.
2. Register the production invoker in AnyApp composition and expose only the dedicated authenticated route.
3. Add Hermit's host adapter that maps each creative stage to this request/response contract and preserves provenance in the durable creator journal.
4. Have the creator request a field note, inspect the immutable draft, and separately assert rights for the exact revision.
5. Require explicit host authorization before CreatorNetwork publication; independently read back the exact private artifact and bytes.
6. Only after the text workflow passes should Visualize create an original SVG artifact and CreatorNetwork receive its finalized bytes/reference.

No Pages visitor may silently invoke a developer's local model host. Browser-only Pages remains a showcase until an explicit installed AnyApp handoff exists. Never expose provider credentials, raw authorization headers, or secret-bearing configuration to Hermit browser code or CreatorNetwork.
