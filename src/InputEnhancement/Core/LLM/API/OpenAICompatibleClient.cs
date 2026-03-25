using System.Text;
using System.Net.Http;
using System.Text.Json;
using System.Net.Http.Headers;

namespace InputEnhancement.Core.LLM;

// 发送 OpenAI 兼容协议的 HTTP 请求
public sealed class OpenAICompatibleClient : ILlmClient, IDisposable
{
    private static readonly SocketsHttpHandler SharedHandler = new()
    {
        PooledConnectionLifetime = TimeSpan.FromMinutes(10),  // 连接最多10分钟
        PooledConnectionIdleTimeout = TimeSpan.FromMinutes(2),  // 连接空闲2分钟后回收
        MaxConnectionsPerServer = 20,  // 最多20个TCP连接
        AutomaticDecompression = System.Net.DecompressionMethods.All  // 自动解压
    };

    private readonly HttpClient _http;
    private readonly LlmOptions _opt;

    public OpenAICompatibleClient(LlmOptions options)
    {
        _opt = options ?? throw new ArgumentNullException(nameof(options));

        if (string.IsNullOrWhiteSpace(_opt.BaseUrl))
            throw new ArgumentException("BaseUrl is empty.", nameof(options));
        if (string.IsNullOrWhiteSpace(_opt.ApiKey))
            throw new ArgumentException("ApiKey is empty.", nameof(options));

        _http = new HttpClient(SharedHandler, disposeHandler: false)
        {
            BaseAddress = new Uri(_opt.BaseUrl, UriKind.Absolute),
            Timeout = _opt.Timeout
        };

        _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _opt.ApiKey);
        _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
    }

    public async Task<string> ChatAsync(string userText, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(userText))
            throw new ArgumentException("userText is empty.", nameof(userText));

        var payload = new
        {
            model = _opt.Model,
            messages = new object[]
            {
                new { role = "system", content = _opt.SystemPrompt },
                new { role = "user", content = userText }
            },
            temperature = _opt.Temperature,
            max_tokens = _opt.MaxTokens,
            stream = false
        };

        var path = _opt.ChatCompletionsPath;  // 相对路径

        // 构造 HTTP POST 请求
        using var req = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json")
        };

        // #if DEBUG
        // var finalUriDbg = new Uri(_http.BaseAddress!, req.RequestUri!);
        // System.Diagnostics.Debug.WriteLine($"[LLM] POST {finalUriDbg}");
        // #endif

        try
        {
            using var resp = await _http.SendAsync(
                req,
                HttpCompletionOption.ResponseContentRead,
                ct
            ).ConfigureAwait(false);

            var text = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);

            if (!resp.IsSuccessStatusCode)
            {
                var finalUri = new Uri(_http.BaseAddress!, req.RequestUri!);
                throw new LlmHttpException(
                    (int)resp.StatusCode,
                    $"{resp.ReasonPhrase ?? "HTTP error"} @ {finalUri}",
                    text);
            }

            return text;
        }
        catch (OperationCanceledException ex) when (!ct.IsCancellationRequested)
        {
            throw new LlmTimeoutException(
                $"LLM request timed out after {_opt.Timeout.TotalMilliseconds:0} ms.",
                ex);
        }
    }

    // 释放 HttpClient
    public void Dispose() => _http.Dispose();
}

// LLM HTTP 请求异常
public sealed class LlmHttpException : Exception
{
    public int StatusCode { get; }
    public string? ResponseBody { get; }

    public LlmHttpException(int statusCode, string message, string? responseBody)
        : base($"LLM HTTP {statusCode}: {message}")
    {
        StatusCode = statusCode;
        ResponseBody = responseBody;
    }
}