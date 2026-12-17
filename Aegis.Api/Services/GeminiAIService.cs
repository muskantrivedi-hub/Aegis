
using Aegis.Api.Services.AI;
using Google.GenAI;

namespace Aegis.Api.Services;

public class GeminiAnalysisResult
{
    public bool Success { get; set; }
    public string? Text { get; set; }
    public string Model { get; set; } = string.Empty;
    public string? FailureReason { get; set; }
}

/// <summary>
/// Optional Gemini integration. Aegis must work without an API key: every
/// failure path returns a result with Success = false so the caller can
/// use the rule-based fallback. The key is never logged or returned.
/// </summary>
public class GeminiAIService
{
    private readonly Client? _geminiClient;
    private readonly ILogger<GeminiAIService> _logger;
    private readonly string _model;
    private readonly TimeSpan _timeout;

    public GeminiAIService(IConfiguration configuration, ILogger<GeminiAIService> logger)
    {
        _logger = logger;
        string? apiKey = configuration["Gemini:ApiKey"];
        _model = configuration["Gemini:Model"] is { Length: > 0 } m ? m : "gemini-3.8-flash";
        _timeout = TimeSpan.FromSeconds(
            int.TryParse(configuration["Gemini:TimeoutSeconds"], out var t) && t > 0 ? t : 45);

        if (!string.IsNullOrWhiteSpace(apiKey))
        {
            _geminiClient = new Client(apiKey: apiKey);
        }
    }

    // Shared across requests (the service is scoped).
    private static DateTime? _rejectedUntil;
    private static string _rejectedReason = string.Empty;

    public bool IsConfigured => _geminiClient != null;

    public string Model => _model;

    public async Task<GeminiAnalysisResult> AnalyzeAsync(IncidentContext context)
    {
        var result = new GeminiAnalysisResult { Model = _model };

        if (_geminiClient == null)
        {
            result.FailureReason = "Gemini API key is not configured.";
            return result;
        }

        // After Gemini rejected a request (quota exhausted, invalid key or model),
        // fall back immediately for a while instead of waiting for a timeout each time.
        if (_rejectedUntil is { } until && DateTime.UtcNow < until)
        {
            result.FailureReason = $"{_rejectedReason} Gemini calls are paused until {until:HH:mm} UTC.";
            return result;
        }

        string prompt = BuildPrompt(context);

        for (int attempt = 1; attempt <= 2; attempt++)
        {
            try
            {
                var call = _geminiClient.Models.GenerateContentAsync(model: _model, contents: prompt);
                var finished = await Task.WhenAny(call, Task.Delay(_timeout));

                if (finished != call)
                {
                    result.FailureReason = $"Gemini did not respond within {_timeout.TotalSeconds:0} seconds.";
                    _logger.LogWarning("Gemini timeout on attempt {Attempt}.", attempt);
                    _ = call.ContinueWith(t => _ = t.Exception, TaskContinuationOptions.OnlyOnFaulted);
                    // Do not retry after a timeout: keep the investigator waiting at most one timeout.
                    return result;
                }

                var response = await call;
                string? text = response.Text;

                if (string.IsNullOrWhiteSpace(text))
                {
                    result.FailureReason = "Gemini returned an empty response.";
                    continue;
                }

                result.Success = true;
                result.Text = text.Trim();
                result.FailureReason = null;
                return result;
            }
            catch (Exception ex)
            {
                // Log type and message only; never the API key or full request.
                _logger.LogWarning("Gemini attempt {Attempt} failed: {Type} - {Message}", attempt, ex.GetType().Name, ex.Message);

                // ClientError = the request was rejected (4xx: quota, key, model). Retrying will not help.
                if (ex.GetType().Name == "ClientError")
                {
                    bool quota = ex.Message.Contains("quota", StringComparison.OrdinalIgnoreCase) ||
                                 ex.Message.Contains("rate limit", StringComparison.OrdinalIgnoreCase);
                    _rejectedReason = quota
                        ? "Gemini quota exceeded for this API key (rate or daily limit)."
                        : "Gemini rejected the request (check the API key and model name).";
                    _rejectedUntil = DateTime.UtcNow.AddMinutes(quota ? 10 : 2);
                    result.FailureReason = _rejectedReason;
                    return result;
                }

                result.FailureReason = $"Gemini request failed ({ex.GetType().Name}).";
                if (attempt < 2) await Task.Delay(TimeSpan.FromSeconds(2));
            }
        }

        return result;
    }

    private static string BuildPrompt(IncidentContext context) => $"""
        You are Aegis, an IT incident investigation assistant supporting a human on-call engineer.
        Analyse ONLY the incident described below. Base every statement on the supplied data and
        refer to the specific server, metric values and timings it contains. Do not produce generic text.

        IMPORTANT RULES
        - The monitoring data is SIMULATED by the Aegis platform; you have not accessed any real server.
        - Never state a root cause as confirmed. Present causes as ranked hypotheses with the evidence
          that supports or weakens each one, and say what would confirm or rule it out.
        - If the evidence is insufficient, say so explicitly.
        - Do not recommend executing destructive commands automatically. Every action requires human approval.
        - The severity and priority were calculated by Aegis rules; comment on whether the evidence
          supports them, but do not silently change them.

        INCIDENT CONTEXT
        {context.Describe()}

        Respond in concise Markdown using exactly these headings:
        ## 1. Incident Summary
        ## 2. Observed Evidence
        ## 3. Root-Cause Hypotheses (unconfirmed)
        ## 4. Business Impact
        ## 5. Severity and Priority Reasoning
        ## 6. Investigation Steps
        ## 7. Resolution Recommendations (require human approval)
        ## 8. Confidence and Limitations
        Keep the whole answer under 450 words.
        """;
}
