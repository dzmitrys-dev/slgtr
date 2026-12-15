using System.Net;
using Slgtr.Agent;

namespace Slgtr.Tests;

public class DecisionVerifierTests
{
    [Theory]
    [InlineData(0.05, DecisionBand.No)]
    [InlineData(0.5, DecisionBand.Review)]
    [InlineData(0.95, DecisionBand.Yes)]
    public void Probability_is_mapped_to_an_action_band(double probability, DecisionBand expected)
    {
        Assert.Equal(expected, DecisionVerifier.Band(probability));
    }

    [Fact]
    public async Task Batch_answers_are_read_by_question_name()
    {
        var handler = new StubHandler("""
            {"model":"microsoft/microsoft-decision-1.1","answers":{
              "T1":{"type":"noul","noul":0.997},"T3":{"type":"noul","noul":0.12}}}
            """);
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://openrouter.ai/api/v1/") };
        var verifier = DecisionVerifier.ForHttpClient(new LlmOptions { ApiKey = "test" }, http);

        var answers = await verifier.EvidenceAsync(new Dictionary<string, (string State, string Time)>
        {
            ["T1"] = ("Deadline moved to 3:00 PM.", "15:00"),
            ["T3"] = ("Правки до 14:00.", "14:00"),
        }, CancellationToken.None);

        Assert.Equal(0.997, answers["T1"]);
        Assert.Equal(0.12, answers["T3"]);
        Assert.Equal("/api/v1/decisions", handler.Path);
        Assert.Contains("microsoft/microsoft-decision-1.1", handler.Body);
        Assert.DoesNotContain("test", handler.Body ?? "");
    }

    private sealed class StubHandler(string response) : HttpMessageHandler
    {
        public string? Path { get; private set; }
        public string? Body { get; private set; }
        public string? Authorization { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Path = request.RequestUri?.AbsolutePath;
            Body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            Authorization = request.Headers.Authorization?.ToString();
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(response),
            };
        }
    }
}
