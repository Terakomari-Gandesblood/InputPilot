namespace InputEnhancement.Core.LLM;

public sealed class LlmClientHost : ILlmClient, IDisposable
{
    private readonly object _sync = new();  // 同步锁，保护 client 切换和 inflight 计数
    private ILlmClient _client;  // 当前的 LLM Client
    private int _fingerprint;  // 当前的配置指纹，判断是否需要重建 client
    private int _inflight;  // 当前正在执行的请求数量
    private readonly List<IDisposable> _pendingDispose = new();  // 等待释放的旧 client 列表
    private const int UnavailableFingerprint = int.MinValue;

    public LlmClientHost()
    {
        _client = new UnavailableLlmClient("LLM is not configured.");
        _fingerprint = UnavailableFingerprint;
    }

    public LlmClientHost(LlmOptions initial) : this()
    {
        Update(initial);
    }

    public Task<string> ChatAsync(string userText, CancellationToken ct = default)
    {
        ILlmClient client;
        lock (_sync)
        {
            _inflight++;
            client = _client;
        }

        return ChatCoreAsync(client, userText, ct);
    }

    private async Task<string> ChatCoreAsync(ILlmClient client, string userText, CancellationToken ct)
    {
        try
        {
            return await client.ChatAsync(userText, ct).ConfigureAwait(false);
        }
        finally
        {
            lock (_sync)
            {
                _inflight--;
                if (_inflight == 0)
                    DisposePending_NoLock();
            }
        }
    }

    public void SetUnavailable(Exception ex)
    {
        var message = ex?.Message ?? "LLM is not configured.";

        lock (_sync)
        {
            if (_client is IDisposable old)
                _pendingDispose.Add(old);

            _client = new UnavailableLlmClient(message);
            _fingerprint = UnavailableFingerprint;

            if (_inflight == 0)
                DisposePending_NoLock();
        }
    }

    public void Update(LlmOptions options)
    {
        var fp = Fingerprint(options);

        lock (_sync)
        {
            if (fp == _fingerprint)
                return;

            var newClient = CreateClient(options);
            if (_client is IDisposable old)
                _pendingDispose.Add(old);

            _client = newClient;
            _fingerprint = fp;

            if (_inflight == 0)
                DisposePending_NoLock();
        }
    }

    private static int Fingerprint(LlmOptions o)
    {
        var hc = new HashCode();
        hc.Add(o.ProviderId ?? "", StringComparer.OrdinalIgnoreCase);
        hc.Add(o.BaseUrl ?? "", StringComparer.OrdinalIgnoreCase);
        hc.Add(o.ChatCompletionsPath ?? "", StringComparer.OrdinalIgnoreCase);
        hc.Add(o.Model ?? "", StringComparer.Ordinal);
        hc.Add(o.Timeout);
        hc.Add(o.Temperature);
        hc.Add(o.MaxTokens);
        hc.Add(o.SystemPrompt ?? "", StringComparer.Ordinal);
        hc.Add(o.ApiKey ?? "", StringComparer.Ordinal);
        return hc.ToHashCode();
    }

    // 创建 LLM Client 实例
    private static ILlmClient CreateClient(LlmOptions opt)
    {
        return new OpenAICompatibleClient(opt);
    }

    // 释放旧 client
    private void DisposePending_NoLock()
    {
        if (_pendingDispose.Count == 0) return;

        foreach (var d in _pendingDispose)
        {
            try { d.Dispose(); } catch { /* ignore */ }
        }
        _pendingDispose.Clear();
    }

    public void Dispose()
    {
        lock (_sync)
        {
            (_client as IDisposable)?.Dispose();
            DisposePending_NoLock();
        }
    }
}