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

- `AnyAppCreativeModelHostFactory` can compose a production `HeadlessAiAgent`, provider adapter, request-time environment header provider, and owned transport from explicit process configuration; `MainWindow` registers it only on a trusted launch when that configuration validates. The current process has not supplied that configuration.
- No provider profile/model or credential is currently configured in the running AnyApp process. The opt-in environment factory supports `openai-responses`, `anthropic-messages`, and `gemini-generate-content`; it requires `ANYAPP_HERMIT_ENDPOINT`, `ANYAPP_HERMIT_MODEL`, and `ANYAPP_HERMIT_API_KEY`, with provider selection in `ANYAPP_HERMIT_PROVIDER`.
- The API key is checked for presence at startup but is not retained in the factory; `EnvironmentHeadlessAiHeaderProvider` reads it again for each invocation. Optional settings are `ANYAPP_HERMIT_PROFILE_ID` and `ANYAPP_HERMIT_MAX_OUTPUT_TOKENS`.
- The dedicated `POST /creative/generate` route is now mounted on `AnyAppWebBridge`, guarded by the per-launch token and exact allowed Origin, with strict JSON fields, the existing 64 KiB body bound, and a two-request concurrency ceiling. It returns 503 until the host registers a configured `AnyAppCreativeModelHost`.
- No live provider call, durable Hermit provider trace, creator review, rights assertion, or CreatorNetwork publication is claimed.

The existing generic WebBridge command parser remains presentation-only; generation is a separate route and cannot be invoked as a generic presentation command. The route accepts the launch token in `X-AnyApp-Launch-Token` (the legacy query-token path remains compatible), validates the configured Origin, and permits unauthenticated `OPTIONS` only for that exact allowed Origin. Contract tests reject caller-supplied provider/profile fields. The next integration step is composing the host-configured HeadlessAi profile, adapter, and request-time secret provider; no secret-bearing response fields are permitted.

## First end-to-end acceptance

1. Configure a host-owned HeadlessAi profile and request-time secret provider outside browser-controlled input.
2. Register the production invoker in AnyApp composition and expose only the dedicated authenticated route.
3. Add Hermit's host adapter that maps each creative stage to this request/response contract and preserves provenance in the durable creator journal.
4. Have the creator request a field note, inspect the immutable draft, and separately assert rights for the exact revision.
5. Require explicit host authorization before CreatorNetwork publication; independently read back the exact private artifact and bytes.
6. Only after the text workflow passes should Visualize create an original SVG artifact and CreatorNetwork receive its finalized bytes/reference.

No Pages visitor may silently invoke a developer's local model host. Browser-only Pages remains a showcase until an explicit installed AnyApp handoff exists. Never expose provider credentials, raw authorization headers, or secret-bearing configuration to Hermit browser code or CreatorNetwork.
