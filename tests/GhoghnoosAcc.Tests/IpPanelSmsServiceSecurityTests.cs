using System.Net;
using GhoghnoosAcc.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace GhoghnoosAcc.Tests;

public sealed class IpPanelSmsServiceSecurityTests
{
    [Theory]
    [InlineData("http://edge.ippanel.com/v1")]
    [InlineData("https://user:password@edge.ippanel.com/v1")]
    [InlineData("https://edge.ippanel.com/v1?token=secret")]
    [InlineData("https://edge.ippanel.com/v1#fragment")]
    public async Task SendAsync_RejectsUnsafeBaseUrlBeforeNetworkRequest(string baseUrl)
    {
        var handler = new RecordingHandler();
        using var client = new HttpClient(handler);
        var service = CreateService(client, baseUrl);

        var result = await service.SendAsync("+989120000000", "test");

        Assert.False(result.Success);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task SendAsync_AllowsHttpsAndSendsAuthorizationHeader()
    {
        var handler = new RecordingHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(
                """{"meta":{"status":true,"message":"accepted"},"data":{"message_outbox_ids":[123]}}""")
        });
        using var client = new HttpClient(handler);
        var service = CreateService(client, "https://edge.ippanel.com/v1");

        var result = await service.SendAsync("+989120000000", "test");

        Assert.True(result.Success);
        var request = Assert.Single(handler.Requests);
        Assert.Equal("https://edge.ippanel.com/v1/api/send", request.Uri!.AbsoluteUri);
        Assert.Equal("test-api-key", request.Authorization);
    }

    private static IpPanelSmsService CreateService(HttpClient client, string baseUrl)
    {
        var options = Options.Create(new IpPanelSmsOptions
        {
            BaseUrl = baseUrl,
            ApiKey = "test-api-key",
            SenderNumber = "3000505"
        });

        return new IpPanelSmsService(
            client,
            options,
            NullLogger<IpPanelSmsService>.Instance);
    }

    private sealed class RecordingHandler(
        Func<HttpRequestMessage, HttpResponseMessage>? responseFactory = null) : HttpMessageHandler
    {
        public List<(Uri? Uri, string? Authorization)> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Requests.Add((request.RequestUri, request.Headers.TryGetValues("Authorization", out var values)
                ? values.SingleOrDefault()
                : null));

            return Task.FromResult(responseFactory?.Invoke(request) ?? new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"meta":{"status":true}}""")
            });
        }
    }
}
