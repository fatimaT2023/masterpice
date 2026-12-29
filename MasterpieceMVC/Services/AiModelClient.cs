using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace MasterpieceMVC.Services;

// Sends a prompt to a language model and returns its text (settings: "Ai" in appsettings.json).
//  1. Groq (fast, needs internet), only when Ai:Groq:ApiKey is set. Keep the key in user secrets, never in a file in the repository.
//  2. Ollama on this machine, when Groq has no key, is offline or its free limit is used up.
// Ai:Provider = "ollama" keeps everything on this machine even when a key is set.
public partial class AiModelClient(IHttpClientFactory http, IConfiguration config, ILogger<AiModelClient> log)
{
    private string? GroqKey => string.Equals(config["Ai:Provider"], "ollama", StringComparison.OrdinalIgnoreCase) ? null
        : string.IsNullOrWhiteSpace(config["Ai:Groq:ApiKey"]) ? null : config["Ai:Groq:ApiKey"]!.Trim();

    // With a schema, the returned text is always a readable JSON object. useLocal = false skips Ollama;
    // think = true lets the Groq model weigh its answer a little longer.
    // groqModels: which list of the settings to use. Each Groq model has its own free limit, so small sorting work
    // (Ai:Groq:SortModels) does not use up the questions of the chat.
    public async Task<(string? Text, string? Model)> AskAsync(JsonArray messages, JsonObject? schema, int maxTokens, double temperature, CancellationToken cancel, bool useLocal = true, bool think = false, string groqModels = "Models")
    {
        if (GroqKey is { } key)
            foreach (var model in Models("Ai:Groq:" + groqModels))
            {
                var (text, tryNext) = await TryAsync("Groq", model, config.GetValue("Ai:Groq:TimeoutSeconds", 20), schema != null,
                    () => GroqRequest(key, model, messages, schema, maxTokens, temperature, think), j => j["choices"]?[0]?["message"]?["content"], cancel);
                if (text != null) return (text, model);
                if (!tryNext) break;
            }

        if (!useLocal) return (null, null);
        foreach (var model in Models("Ai:Models"))
        {
            if (cancel.IsCancellationRequested) break;
            var (text, _) = await TryAsync("Ollama", model, config.GetValue("Ai:TimeoutSeconds", 90), schema != null,
                () => OllamaRequest(model, messages, schema, maxTokens, temperature), j => j["message"]?["content"], cancel);
            if (text != null) return (text, model);
        }
        return (null, null);
    }

    private IEnumerable<string> Models(string section) =>
        (config.GetSection(section).Get<string[]>() ?? []).Where(m => !string.IsNullOrWhiteSpace(m));

    // TryNext is false when another model of the same provider would fail the same way (bad key, no internet).
    private async Task<(string? Text, bool TryNext)> TryAsync(string provider, string model, int seconds, bool json,
        Func<HttpRequestMessage> build, Func<JsonObject, JsonNode?> content, CancellationToken cancel)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        limit.CancelAfter(TimeSpan.FromSeconds(seconds));
        try
        {
            using var request = build();
            using var response = await http.CreateClient("ai").SendAsync(request, limit.Token);
            if (!response.IsSuccessStatusCode)
            {
                log.LogWarning("{Provider} model {Model} answered {Status}, try again after {Seconds} seconds", provider, model, (int)response.StatusCode, response.Headers.RetryAfter?.Delta?.TotalSeconds);
                // A model sometimes breaks its own JSON; Groq answers 400 with a code that says so. The words themselves are never logged.
                if (response.StatusCode == HttpStatusCode.BadRequest) log.LogWarning("{Provider} said {Code}", provider, JsonNode.Parse(await response.Content.ReadAsStringAsync(limit.Token))?["error"]?["code"]?.ToString());
                return (null, response.StatusCode is not (HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden));
            }
            var body = await response.Content.ReadFromJsonAsync<JsonObject>(limit.Token);
            var text = ThinkBlock().Replace(body == null ? "" : content(body)?.GetValue<string>() ?? "", "").Trim();
            if (text.Length == 0 || (json && JsonNode.Parse(text) is not JsonObject))
            {
                log.LogWarning("{Provider} model {Model} gave no usable answer", provider, model);
                return (null, true);
            }
            log.LogInformation("{Provider} model {Model} answered", provider, model);
            return (text, true);
        }
        catch (HttpRequestException e)
        {
            log.LogWarning("{Provider} could not be reached: {Error}", provider, e.Message);
            return (null, false);
        }
        catch (Exception e) when (e is OperationCanceledException or JsonException or InvalidOperationException or FormatException)
        {
            log.LogWarning("{Provider} model {Model} did not answer: {Error}", provider, model, e.Message);
            return (null, !cancel.IsCancellationRequested);
        }
    }

    private HttpRequestMessage GroqRequest(string key, string model, JsonArray messages, JsonObject? schema, int maxTokens, double temperature, bool think)
    {
        var body = new JsonObject
        {
            ["model"] = model, ["messages"] = messages.DeepClone(), ["temperature"] = temperature,
            // The model's own reasoning counts as output too, so it gets some room on top of the answer.
            ["max_completion_tokens"] = maxTokens + (think ? 1400 : 700)
        };
        if (model.StartsWith("openai/gpt-oss")) { body["reasoning_effort"] = think ? "medium" : "low"; body["include_reasoning"] = false; }
        else if (model.StartsWith("qwen/")) { body["reasoning_effort"] = "none"; body["reasoning_format"] = "hidden"; }
        if (schema != null)
            body["response_format"] = new JsonObject
            {
                ["type"] = "json_schema",
                ["json_schema"] = new JsonObject { ["name"] = "answer", ["strict"] = true, ["schema"] = Strict(schema) }
            };
        var request = new HttpRequestMessage(HttpMethod.Post, (config["Ai:Groq:Url"] ?? "https://api.groq.com/openai/v1").TrimEnd('/') + "/chat/completions")
        {
            Content = JsonContent.Create(body)
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        return request;
    }

    // Strict mode wants every field required and no extra fields. List lengths are cut by the caller.
    private static JsonObject Strict(JsonObject schema)
    {
        var copy = (JsonObject)schema.DeepClone();
        copy["additionalProperties"] = false;
        if (copy["properties"] is JsonObject fields)
        {
            copy["required"] = new JsonArray(fields.Select(f => (JsonNode?)JsonValue.Create(f.Key)).ToArray());
            foreach (var field in fields) (field.Value as JsonObject)?.Remove("maxItems");
        }
        return copy;
    }

    private HttpRequestMessage OllamaRequest(string model, JsonArray messages, JsonObject? schema, int maxTokens, double temperature)
    {
        var body = new JsonObject
        {
            ["model"] = model, ["stream"] = false, ["think"] = false, ["messages"] = messages.DeepClone(),
            ["keep_alive"] = "30m",   // loading the model takes about half a minute on a small machine
            ["options"] = new JsonObject { ["num_predict"] = maxTokens, ["temperature"] = temperature }
        };
        if (schema != null) body["format"] = schema.DeepClone();
        return new HttpRequestMessage(HttpMethod.Post, (config["Ai:OllamaUrl"] ?? "http://localhost:11434").TrimEnd('/') + "/api/chat")
        {
            Content = JsonContent.Create(body)
        };
    }

    [GeneratedRegex("<think>.*?</think>", RegexOptions.Singleline)]
    private static partial Regex ThinkBlock();
}
