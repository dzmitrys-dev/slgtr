using System.ClientModel.Primitives;
using System.Globalization;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.AI;

namespace Slgtr.Agent;

/// <summary>
/// Headers OpenRouter understands and the OpenAI SDK does not expose: the exact-response cache
/// (identical pastes are answered instantly and for free) and a session id that keeps a conversation
/// on one provider while its prompt cache is warm.
/// </summary>
internal sealed class OpenRouterHeadersPolicy(int cacheTtlSeconds) : PipelinePolicy
{
    public override void Process(PipelineMessage message, IReadOnlyList<PipelinePolicy> pipeline, int currentIndex)
    {
        Add(message);
        ProcessNext(message, pipeline, currentIndex);
    }

    public override async ValueTask ProcessAsync(PipelineMessage message, IReadOnlyList<PipelinePolicy> pipeline, int currentIndex)
    {
        Add(message);
        await ProcessNextAsync(message, pipeline, currentIndex);
    }

    private void Add(PipelineMessage message)
    {
        var headers = message.Request.Headers;
        headers.Add("X-OpenRouter-Cache", "true");
        headers.Add("X-OpenRouter-Cache-TTL", cacheTtlSeconds.ToString(CultureInfo.InvariantCulture));
        headers.Add("x-session-id", "slgtr");
        headers.Add("X-Title", "slgtr");
    }
}

/// <summary>
/// Remembers the last response that went through the inner client so the caller can read which model
/// served it and how many tokens it used. Read under <see cref="MailAgents"/>'s gate, so one field is enough.
/// </summary>
internal sealed class CapturingChatClient(IChatClient inner) : IChatClient
{
    public ChatResponse? Last { get; private set; }

    public async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var response = await inner.GetResponseAsync(messages, options, cancellationToken);
        Last = response;
        return response;
    }

    public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        await foreach (var update in inner.GetStreamingResponseAsync(messages, options, cancellationToken))
        {
            yield return update;
        }
    }

    public object? GetService(Type serviceKey, object? serviceKey2 = null) =>
        serviceKey == typeof(CapturingChatClient) ? this : inner.GetService(serviceKey, serviceKey2);

    public void Dispose()
    {
    }
}
