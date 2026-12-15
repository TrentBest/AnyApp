using Xunit;

namespace TheSingularityWorkshop.AnyApp.Tests;

public sealed class AnyAppCreativeModelHostTests
{
    [Fact]
    public async Task GenerationUsesHostConfiguredIdentityAndPreservesProviderObservedMetadata()
    {
        var invoker = new FakeInvoker(new AnyAppCreativeModelInvocation(
            "A field note from the Workshop.",
            "revision-7",
            "provider-request-42"));
        var host = new AnyAppCreativeModelHost(
            invoker,
            "local-creator",
            "headless-ai",
            "configured-model");

        var response = await host.GenerateAsync(Request("creation"));

        Assert.Equal(AnyAppCreativeModelHost.ResponseSchema, response.Schema);
        Assert.Equal(RequestId, response.CorrelationId);
        Assert.Equal("A field note from the Workshop.", response.Text);
        Assert.Equal("local-creator", response.Provenance.ProfileId);
        Assert.Equal("headless-ai", response.Provenance.AdapterId);
        Assert.Equal("configured-model", response.Provenance.ModelId);
        Assert.Equal("revision-7", response.Provenance.ModelRevision);
        Assert.Equal("provider-request-42", response.Provenance.ProviderRequestId);
        Assert.Equal("succeeded", response.Provenance.ResponseStatus);
        Assert.NotEqual(default, response.Provenance.CompletedAt);
        Assert.Equal("Write a field note.", invoker.Prompt);
    }

    [Theory]
    [InlineData("unknown")]
    [InlineData("")]
    public async Task UnsupportedPurposeIsRejectedBeforeProviderInvocation(string purpose)
    {
        var invoker = new FakeInvoker(new AnyAppCreativeModelInvocation("unused"));
        var host = CreateHost(invoker);

        await Assert.ThrowsAsync<ArgumentException>(() => host.GenerateAsync(Request(purpose)));

        Assert.False(invoker.Called);
    }

    [Fact]
    public async Task CallerCannotChooseProviderProfileOrModel()
    {
        var invoker = new FakeInvoker(new AnyAppCreativeModelInvocation("result"));
        var host = CreateHost(invoker);

        var response = await host.GenerateAsync(Request("topic"));

        Assert.Equal("host-profile", response.Provenance.ProfileId);
        Assert.Equal("host-adapter", response.Provenance.AdapterId);
        Assert.Equal("host-model", response.Provenance.ModelId);
    }

    [Fact]
    public async Task OversizedPromptIsRejectedBeforeProviderInvocation()
    {
        var invoker = new FakeInvoker(new AnyAppCreativeModelInvocation("unused"));
        var host = CreateHost(invoker);
        var request = Request("creation") with
        {
            Prompt = new string('x', AnyAppCreativeModelHost.MaxPromptCharacters + 1)
        };

        await Assert.ThrowsAsync<ArgumentException>(() => host.GenerateAsync(request));

        Assert.False(invoker.Called);
    }

    [Fact]
    public async Task OutputLimitIsEnforcedAfterProviderInvocation()
    {
        var invoker = new FakeInvoker(new AnyAppCreativeModelInvocation(
            new string('x', AnyAppCreativeModelHost.MaxOutputCharacters + 1)));
        var host = CreateHost(invoker);

        await Assert.ThrowsAsync<InvalidOperationException>(() => host.GenerateAsync(Request("revision")));
    }

    [Fact]
    public async Task CancellationIsPropagatedWithoutCallingProvider()
    {
        var invoker = new FakeInvoker(new AnyAppCreativeModelInvocation("unused"));
        var host = CreateHost(invoker);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            host.GenerateAsync(Request("reflection"), cancellation.Token));

        Assert.False(invoker.Called);
    }

    private static readonly Guid RequestId = Guid.Parse("8a7f34a1-bf80-4f8c-96a1-01a0cc7b5e21");

    private static AnyAppCreativeModelRequest Request(string purpose) => new(
        AnyAppCreativeModelHost.RequestSchema,
        RequestId,
        purpose,
        "You are Hermit's creative collaborator.",
        "Write a field note.");

    private static AnyAppCreativeModelHost CreateHost(FakeInvoker invoker) =>
        new(invoker, "host-profile", "host-adapter", "host-model");

    private sealed class FakeInvoker(AnyAppCreativeModelInvocation result) : IAnyAppCreativeModelInvoker
    {
        public bool Called { get; private set; }
        public string? Prompt { get; private set; }

        public Task<AnyAppCreativeModelInvocation> InvokeAsync(
            string systemPrompt,
            string prompt,
            CancellationToken cancellationToken)
        {
            Called = true;
            Prompt = prompt;
            return Task.FromResult(result);
        }
    }
}
