using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using AiOverviewTracker.Application.Abstractions;
using AiOverviewTracker.Domain.Interfaces;
using AiOverviewTracker.Domain.Models;
using AiOverviewTracker.Infrastructure.Options;
using Microsoft.Extensions.Options;

namespace AiOverviewTracker.Infrastructure.Services;

public sealed class GeminiQueryGenerator(HttpClient httpClient, IOptions<GeminiOptions> options) : IQueryGenerator
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly GeminiOptions _options = options.Value;
    
    private const int TargetQueryCount = 100;

    public async Task<QueryGenResult> GenerateAsync(SiteContext site, RunParams runParams, CancellationToken ct)
    {
        var apiKey = Environment.GetEnvironmentVariable("GEMINI_API_KEY");
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new RequestValidationException("GEMINI_API_KEY is required for mode A/B.");
        }

        var baseUrl = (_options.BaseUrl?.TrimEnd('/') ?? "https://generativelanguage.googleapis.com");
        var endpoint = $"{baseUrl}/v1beta/models/{Uri.EscapeDataString(_options.Model)}:generateContent";
        using var message = new HttpRequestMessage(HttpMethod.Post, endpoint);
        message.Headers.Add("x-goog-api-key", apiKey);

        var payload = new
        {
            systemInstruction = new
            {
                parts = new object[]
                {
                    new { text = "Generate search queries for tracking AI Overview visibility. Return strict JSON only." }
                }
            },
            contents = new object[]
            {
                new
                {
                    parts = new object[]
                    {
                        new { text = BuildPrompt(site, runParams) }
                    }
                }
            },
            generationConfig = new
            {
                temperature = 0.4,
                responseMimeType = "application/json",
                responseJsonSchema = new
                {
                    type = "object",
                    properties = new
                    {
                        topic = new { type = "string" },
                        queries = new
                        {
                            type = "array",
                            items = new { type = "string" },
                            minItems = 1
                        }
                    },
                    required = new[] { "topic", "queries" },
                    additionalProperties = false
                }
            }
        };

        message.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
        using var response = await httpClient.SendAsync(message, ct);
        if (!response.IsSuccessStatusCode)
        {
            var error = await response.Content.ReadAsStringAsync(ct);
            throw new InvalidOperationException(
                $"Gemini request failed with {(int)response.StatusCode} {response.ReasonPhrase}. Body: {error}");
        }

        var completion = await response.Content.ReadFromJsonAsync<GenerateContentResponse>(cancellationToken: ct)
            ?? throw new InvalidOperationException("Gemini response is empty.");

        var content = completion.Candidates
            .FirstOrDefault()?
            .Content?
            .Parts?
            .Select(x => x.Text)
            .FirstOrDefault(x => !string.IsNullOrWhiteSpace(x))
            ?? throw new InvalidOperationException("Gemini response does not contain text.");

        var json = ExtractJson(content);
        var result = JsonSerializer.Deserialize<QueryGenResultPayload>(json, JsonOptions)
            ?? throw new InvalidOperationException("Gemini structured output parsing failed.");

        if (string.IsNullOrWhiteSpace(result.Topic) || result.Queries.Count == 0)
        {
            throw new InvalidOperationException("Gemini response returned empty topic or queries.");
        }

        return new QueryGenResult(result.Topic, result.Queries);
    }

    private static string ExtractJson(string content)
    {
        var trimmed = content.Trim();
        if (!trimmed.StartsWith("```", StringComparison.Ordinal))
        {
            return trimmed;
        }

        var lines = trimmed.Split('\n');
        if (lines.Length <= 2)
        {
            return trimmed;
        }

        var body = lines.Skip(1).ToList();
        if (body.Count > 0 && body[^1].TrimStart().StartsWith("```", StringComparison.Ordinal))
        {
            body.RemoveAt(body.Count - 1);
        }

        return string.Join('\n', body).Trim();
    }

    private static string BuildPrompt(SiteContext site, RunParams runParams)
    {
        var geo = string.IsNullOrWhiteSpace(runParams.Geo) ? "RU" : runParams.Geo;
        var language = string.IsNullOrWhiteSpace(runParams.Language) ? "ru" : runParams.Language;
        var topic = site.Topic ?? string.Empty;
        var title = site.Title ?? string.Empty;
        var description = site.Description ?? string.Empty;
        var h1 = site.H1 ?? string.Empty;

        return
            $$$"""
            You are an SEO & query-generation assistant. Your goal is to create Google search queries that are likely to trigger Google AI Overviews ("Обзор от ИИ" / AI Overviews / SGE) and that are semantically aligned with the provided website so that the website could plausibly be cited as a source inside the AI Overview.

            INPUT (verbatim, do not invent missing fields):
            - geo: {{{geo}}}  // country/market code for Google SERP (e.g., "RU", "TH", "US"). Use it to localize query context when relevant.
            - language: {{{language}}}  // ISO-like string or human-readable (e.g., "ru", "en", "th", "de"). This MUST control the query language.
            - topic: {{{topic}}}
            - url: {{{site.Url}}}
            - title: {{{title}}}
            - description: {{{description}}}
            - h1: {{{h1}}}

            TASK:
            Generate EXACTLY {{{TargetQueryCount}}} unique Google search queries in the language specified by "language".
            Queries must be strongly relevant to the site's topic and content. Use the site fields to infer the site's core entity, products/services, niche, and audience intent.

            PRIMARY OBJECTIVE:
            Maximize the probability that Google shows AI Overview for each query. Therefore, prefer query patterns that typically require synthesis and multi-step reasoning, such as:
            - "how / why / what is / explain / guide / checklist / best practices"
            - comparisons and "X vs Y", "pros and cons", "which is better"
            - troubleshooting, symptoms->causes->fixes, common mistakes
            - planning, "step-by-step", "template", "examples"
            - "for beginners / advanced", "2026" (use current year), "updated"
            - nuanced constraints ("for small business", "for Thailand", "for iOS", etc.) ONLY if consistent with the website's topic.

            SECONDARY OBJECTIVE:
            Increase chances the website is mentioned/cited in AI Overview by making queries that naturally match what the website likely covers:
            - prefer long-tail queries that align with the title/description/h1
            - include the website's key entity/brand/product name ONLY if it is clearly present in title/h1/url; otherwise do NOT invent a brand name.
            - do NOT use "site:", do NOT force the domain into the query.
            - do NOT claim facts about the website; only infer topics from provided text.

            QUALITY RULES:
            1) Output must be valid JSON and NOTHING else (no markdown, no comments).
            2) JSON schema:
            {{
              "topic": "<topic in the same language as input language; use the provided topic if present, otherwise infer it from the website fields>",
              "queries": [
                "<query 1>",
                "<query 2>",
                "... exactly {{{TargetQueryCount}}} total strings ..."
              ]
            }}
            3) The array "queries" MUST contain exactly {{{TargetQueryCount}}} items.
            4) Each query must be:
               - between 4 and 12 words for most queries (at least 70 of them),
               - and up to 18 words for the rest (for complex questions),
               - not a full sentence every time; vary phrasing naturally.
            5) Uniqueness:
               - no duplicates,
               - no trivial rewordings (avoid changing only one word),
               - keep semantic diversity across the {{{TargetQueryCount}}} queries.
            6) Coverage mix (enforce across the {{{TargetQueryCount}}} query strings):
               - 25% compare (comparisons, alternatives, "vs", "best"),
               - 25% howto (step-by-step, guides),
               - 20% explain (conceptual, "what is/why"),
               - 15% checklist/examples/templates,
               - 15% troubleshoot (problems, mistakes, fixes).
            7) Avoid unsafe/illegal instructions. Avoid medical/legal claims; keep them informational.
            8) If topic is too broad, anchor to what's most explicit in title/description/h1 and generate within that scope.

            PROCESSING HINTS (internal; do not output):
            - Extract key nouns/phrases from title/description/h1/topic.
            - Build query families: beginner, advanced, metrics, pricing, tools, workflow, mistakes, comparisons, definitions, checklists, templates, examples, troubleshooting.
            - Vary intent and difficulty deliberately.

            NOW GENERATE THE JSON OUTPUT.
            """;
    }

    private sealed class GenerateContentResponse
    {
        public List<Candidate> Candidates { get; set; } = new();
    }

    private sealed class Candidate
    {
        public CandidateContent? Content { get; set; }
    }

    private sealed class CandidateContent
    {
        public List<Part>? Parts { get; set; }
    }

    private sealed class Part
    {
        public string? Text { get; set; }
    }

    private sealed class QueryGenResultPayload
    {
        public string Topic { get; set; } = string.Empty;
        public List<string> Queries { get; set; } = new();
    }
}
