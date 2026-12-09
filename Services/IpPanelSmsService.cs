using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace GhoghnoosAcc.Services;

public sealed class IpPanelSmsOptions
{
    public const string SectionName = "Sms:IpPanel";

    public string BaseUrl { get; set; } = "https://edge.ippanel.com/v1";
    public string ApiKey { get; set; } = "";
    public string SenderNumber { get; set; } = "";
}

public sealed record IpPanelSmsTestRequest(string? Recipient);

public sealed record SmsSendResult(
    bool Success,
    string Message,
    string? ProviderMessageId = null,
    int? HttpStatusCode = null);

public interface IIpPanelSmsService
{
    Task<SmsSendResult> SendAsync(
        string recipient,
        string message,
        CancellationToken cancellationToken = default);

    Task<SmsSendResult> SendPatternAsync(
        string recipient,
        string patternCode,
        IReadOnlyDictionary<string, string> parameters,
        CancellationToken cancellationToken = default);
}

public sealed class IpPanelSmsService : IIpPanelSmsService
{
    private readonly HttpClient _httpClient;
    private readonly IpPanelSmsOptions _options;
    private readonly ILogger<IpPanelSmsService> _logger;

    public IpPanelSmsService(
        HttpClient httpClient,
        IOptions<IpPanelSmsOptions> options,
        ILogger<IpPanelSmsService> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;
    }

    public Task<SmsSendResult> SendAsync(
        string recipient,
        string message,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(message))
            return Task.FromResult(new SmsSendResult(false, "متن پیامک الزامی است."));
        if (message.Length > 4000)
            return Task.FromResult(new SmsSendResult(false, "متن پیامک بیش از حد مجاز طولانی است."));

        var body = new
        {
            sending_type = "webservice",
            from_number = _options.SenderNumber,
            message,
            @params = new { recipients = new[] { recipient } }
        };

        return SendRequestAsync(body, recipient, cancellationToken);
    }

    public Task<SmsSendResult> SendPatternAsync(
        string recipient,
        string patternCode,
        IReadOnlyDictionary<string, string> parameters,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(patternCode))
            return Task.FromResult(new SmsSendResult(false, "کد الگوی پیامک الزامی است."));
        if (parameters is null || parameters.Count == 0)
            return Task.FromResult(new SmsSendResult(false, "پارامترهای الگوی پیامک الزامی هستند."));

        var body = new
        {
            sending_type = "pattern",
            from_number = _options.SenderNumber,
            code = patternCode,
            recipients = new[] { recipient },
            @params = parameters
        };

        return SendRequestAsync(body, recipient, cancellationToken);
    }

    private async Task<SmsSendResult> SendRequestAsync(
        object body,
        string recipient,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_options.ApiKey))
            return new SmsSendResult(false, "کلید API پنل پیامکی در تنظیمات امن برنامه ثبت نشده است.");
        if (string.IsNullOrWhiteSpace(_options.SenderNumber))
            return new SmsSendResult(false, "شماره فرستنده پنل پیامکی در تنظیمات ثبت نشده است.");
        if (!IsIranianE164Number(recipient))
            return new SmsSendResult(false, "شماره گیرنده باید با قالب بین‌المللی ایران، مانند +989120000000، وارد شود.");

        // SMS credentials are sent in the Authorization header. Never permit plaintext HTTP,
        // embedded user-info, or query/fragment data in a provider base URL.
        if (!Uri.TryCreate(_options.BaseUrl, UriKind.Absolute, out var baseUri)
            || baseUri.Scheme != Uri.UriSchemeHttps
            || !string.IsNullOrEmpty(baseUri.UserInfo)
            || !string.IsNullOrEmpty(baseUri.Query)
            || !string.IsNullOrEmpty(baseUri.Fragment))
            return new SmsSendResult(false, "آدرس پایه API پنل پیامکی باید HTTPS معتبر و بدون اطلاعات ورود، query یا fragment باشد.");

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, new Uri($"{_options.BaseUrl.TrimEnd('/')}/api/send", UriKind.Absolute));
            request.Headers.TryAddWithoutValidation("Authorization", _options.ApiKey);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            request.Content = new StringContent(
                JsonSerializer.Serialize(body),
                Encoding.UTF8,
                "application/json");

            using var response = await _httpClient.SendAsync(request, cancellationToken);
            var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);
            var providerMessage = TryReadProviderMessage(responseBody);
            var messageId = TryReadMessageId(responseBody);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "IPPanel SMS request failed with HTTP status {StatusCode}. Recipient is masked.",
                    (int)response.StatusCode);
                return new SmsSendResult(
                    false,
                    providerMessage ?? "پنل پیامکی درخواست را نپذیرفت.",
                    null,
                    (int)response.StatusCode);
            }

            var providerAccepted = TryReadMetaStatus(responseBody);
            if (providerAccepted == false)
                return new SmsSendResult(
                    false,
                    providerMessage ?? "پنل پیامکی ارسال را نپذیرفت.",
                    null,
                    (int)response.StatusCode);

            return new SmsSendResult(
                true,
                providerMessage ?? "درخواست ارسال به پنل پیامکی تحویل داده شد.",
                messageId,
                (int)response.StatusCode);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new SmsSendResult(false, "مهلت پاسخ‌گویی پنل پیامکی به پایان رسید.");
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "Could not reach the IPPanel SMS API.");
            return new SmsSendResult(false, "ارتباط با پنل پیامکی برقرار نشد.");
        }
        catch (JsonException)
        {
            return new SmsSendResult(false, "پاسخ پنل پیامکی قابل خواندن نبود.");
        }
    }

    private static bool IsIranianE164Number(string? number) =>
        !string.IsNullOrWhiteSpace(number)
        && number.StartsWith("+98", StringComparison.Ordinal)
        && number.Length is >= 12 and <= 13
        && number[1..].All(char.IsDigit);

    private static string? TryReadProviderMessage(string json)
    {
        using var document = JsonDocument.Parse(json);
        if (document.RootElement.TryGetProperty("meta", out var meta)
            && meta.TryGetProperty("message", out var message)
            && message.ValueKind == JsonValueKind.String)
            return message.GetString();
        return null;
    }

    private static bool? TryReadMetaStatus(string json)
    {
        using var document = JsonDocument.Parse(json);
        if (document.RootElement.TryGetProperty("meta", out var meta)
            && meta.TryGetProperty("status", out var status)
            && status.ValueKind is JsonValueKind.True or JsonValueKind.False)
            return status.GetBoolean();
        return null;
    }

    private static string? TryReadMessageId(string json)
    {
        using var document = JsonDocument.Parse(json);
        if (document.RootElement.TryGetProperty("data", out var data)
            && data.TryGetProperty("message_outbox_ids", out var ids)
            && ids.ValueKind == JsonValueKind.Array
            && ids.GetArrayLength() > 0)
            return ids[0].ToString();
        return null;
    }
}
