
using Google.GenAI;
using System.Net.Http;

namespace Aegis.Api.Services;

public class GeminiAIService
{
    private readonly Client? _geminiClient;

    public GeminiAIService(IConfiguration configuration)
    {
        string? apiKey = configuration["Gemini:ApiKey"];

        // Gemini is optional. Aegis must work without an API key.
        if (!string.IsNullOrWhiteSpace(apiKey))
        {
            _geminiClient = new Client(apiKey: apiKey);
        }
        else
        {
            _geminiClient = null;
        }
    }

    public async Task<string> AnalyzeIncidentAsync(
        string title,
        string description,
        string serverName)
    {
        // If Gemini is unavailable, activate the controller's fallback.
        if (_geminiClient == null)
        {
            throw new InvalidOperationException(
                "Gemini API key is not configured. Using Aegis fallback analysis."
            );
        }

        string prompt = $"""
        You are Aegis, an AI-powered IT incident management assistant.

        Analyze the following IT incident.

        Incident Title: {title}
        Description: {description}
        Server: {serverName}

        Provide your analysis using these headings:

        1. Incident Category
        2. Possible Root Cause
        3. Business Impact
        4. Recommended Troubleshooting Steps
        5. Preventive Measures

        Keep the explanation professional, clear and technically useful.
        Do not claim that you have accessed the actual server.
        Do not recommend executing destructive commands automatically.
        """;

        for (int attempt = 1; attempt <= 3; attempt++)
        {
            try
            {
                var response = await _geminiClient.Models.GenerateContentAsync(
                    model: "gemini-3.8-flash",
                    contents: prompt
                );

                return response.Text ?? "Gemini returned an empty response.";
            }
            catch (ServerError) when (attempt < 3)
            {
                int delaySeconds = attempt * 2;

                Console.WriteLine(
                    $"Gemini temporarily unavailable. Retrying in {delaySeconds} seconds. Attempt {attempt} of 3."
                );

                await Task.Delay(TimeSpan.FromSeconds(delaySeconds));
            }
            catch (HttpRequestException ex) when (attempt < 3)
            {
                int delaySeconds = attempt * 2;

                Console.WriteLine(
                    $"Gemini network error: {ex.Message}. " +
                    $"Retrying in {delaySeconds} seconds. Attempt {attempt} of 3."
                );

                await Task.Delay(TimeSpan.FromSeconds(delaySeconds));
            }
        }

        throw new InvalidOperationException(
            "Gemini analysis failed after three attempts."
        );
    }
}
