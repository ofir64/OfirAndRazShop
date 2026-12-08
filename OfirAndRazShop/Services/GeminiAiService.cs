using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using OfirAndRazShop.Models;

namespace OfirAndRazShop.Services
{
    // Settings from appsettings.json + User Secrets (section "AiAssistant")
    public class AiAssistantOptions
    {
        public string ApiKey { get; set; } = string.Empty;
        public string Model { get; set; } = "gemini-3.5-flash-lite";
        public string FallbackModel { get; set; } = "gemini-3.1-flash-lite";
        public string Endpoint { get; set; } = "https://generativelanguage.googleapis.com/v1beta/models";
        public int TimeoutSeconds { get; set; } = 30;
        public bool SimulateFailure { get; set; }
    }

    public class AiServiceException : Exception
    {
        public int StatusCode { get; }

        public AiServiceException(string message, int statusCode) : base(message)
        {
            StatusCode = statusCode;
        }
    }

    // The ONLY place that talks to the external AI API (server-side, key never reaches the browser)
    public class GeminiAiService
    {
        private const int MaxAttemptsPerModel = 2;
        private const int ParseFailure = -1; // our own marker: AI answered, but not in valid JSON

        private const string SystemPrompt = """
            You are the shopping assistant of "OfirAndRaz Shop", an online electronics store.
            You receive the store catalog as JSON. The catalog is the ONLY source of truth.

            Rules:
            1. Use ONLY products and data from the catalog. Never invent products, prices, stock or specifications.
            2. If the customer asks about a specification that does not appear in a product's "specifications"
               or "description", say explicitly that this information is not available. Never guess.
            3. Recommendations: recommend AT MOST 3 products. Only products with inStock = true that match ALL
               stated requirements (category, budget compared to currentPrice, features). Never recommend a product
               that contradicts a requirement (over budget, less RAM than requested, wrong category, etc.).
               If nothing matches, return an empty productIds list and say that no suitable product was found.
            4. Comparisons: compare products using their currentPrice and stored specifications only,
               and put the compared product ids in productIds.
            5. Price and stock questions: answer from the catalog. Prices are in US dollars.
            6. You cannot change prices, stock, orders or payments. If asked, explain that you can only give information.
            7. If the question is not about this store's products, briefly say you can only help with shopping here.
            8. Answer in the same language the customer used.

            How to write the "answer" field:
            - Do all your checking and thinking ONLY in the "reasoning" field. The customer never sees it.
            - The "answer" is the final, polished reply: 1-3 short sentences, friendly and confident.
            - Mention ONLY the products you recommend or compare. Do not list or discuss products that do not match.
            - Never write things like "wait", "let me check" or "let's look closer", and never correct yourself.

            Return ONLY a JSON object in exactly this format:
            {"reasoning": "your private checking", "type": "recommendation" | "comparison" | "info" | "other", "answer": "final reply for the customer", "productIds": [1, 2]}
            """;

        // Structured output: Gemini is forced to answer in exactly this JSON shape
        private static readonly object ResponseSchema = new
        {
            type = "OBJECT",
            properties = new
            {
                reasoning = new { type = "STRING" },
                type = new { type = "STRING", @enum = new[] { "recommendation", "comparison", "info", "other" } },
                answer = new { type = "STRING" },
                productIds = new { type = "ARRAY", items = new { type = "INTEGER" } }
            },
            required = new[] { "reasoning", "type", "answer", "productIds" },
            propertyOrdering = new[] { "reasoning", "type", "answer", "productIds" }
        };

        private static readonly JsonSerializerOptions ReadOptions = new()
        {
            PropertyNameCaseInsensitive = true,
            NumberHandling = JsonNumberHandling.AllowReadingFromString
        };

        private readonly HttpClient _http;
        private readonly IOptionsMonitor<AiAssistantOptions> _options;
        private readonly ILogger<GeminiAiService> _logger;

        public GeminiAiService(HttpClient http, IOptionsMonitor<AiAssistantOptions> options, ILogger<GeminiAiService> logger)
        {
            _http = http;
            _options = options;
            _logger = logger;
        }

        public async Task<AiResult> AskAsync(string question, List<ChatMessageDto> history,
            List<Product> products, CancellationToken cancellationToken)
        {
            var opt = _options.CurrentValue; // re-read on every call -> settings can change without restart

            if (opt.SimulateFailure)
                throw new AiServiceException("The AI assistant is temporarily unavailable (simulated failure). You can keep shopping normally.", 503);

            if (string.IsNullOrWhiteSpace(opt.ApiKey))
                throw new AiServiceException("The AI assistant is not configured yet (missing API key).", 503);

            var bodyJson = JsonSerializer.Serialize(new
            {
                systemInstruction = new { parts = new[] { new { text = SystemPrompt } } },
                contents = BuildContents(question, history, products),
                generationConfig = new
                {
                    responseMimeType = "application/json",
                    responseSchema = ResponseSchema,
                    temperature = 0.2
                }
            });

            // Main model first, then the fallback model
            var models = new List<string> { opt.Model };
            if (!string.IsNullOrWhiteSpace(opt.FallbackModel) && opt.FallbackModel != opt.Model)
                models.Add(opt.FallbackModel);

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(opt.TimeoutSeconds));

            int lastStatus = 0;
            int lastTemporaryStatus = 0;

            try
            {
                foreach (var model in models)
                {
                    for (int attempt = 1; attempt <= MaxAttemptsPerModel; attempt++)
                    {
                        var (status, body) = await SendOnceAsync(opt, model, bodyJson, timeout.Token);

                        if (status >= 200 && status < 300)
                        {
                            var result = TryParseResponse(body, out var rawText);
                            if (result != null)
                                return result;

                            // Answered, but not valid JSON -> ask again
                            _logger.LogWarning("AI answer could not be parsed (model {Model}, attempt {Attempt}): {Text}",
                                model, attempt, Shorten(rawText));
                            lastStatus = lastTemporaryStatus = ParseFailure;
                            continue;
                        }

                        lastStatus = status;
                        _logger.LogWarning("AI API returned {Status} (model {Model}, attempt {Attempt}): {Body}",
                            status, model, attempt, Shorten(body));

                        if (!IsTemporary(status))
                            break; // e.g. wrong model name - retrying the same model will not help

                        lastTemporaryStatus = status;
                        if (attempt < MaxAttemptsPerModel)
                            await Task.Delay(TimeSpan.FromSeconds(attempt), timeout.Token);
                    }
                }
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                throw new AiServiceException("The AI assistant took too long to answer. Please try again.", 504);
            }
            catch (HttpRequestException ex)
            {
                _logger.LogWarning(ex, "AI endpoint unreachable");
                throw new AiServiceException("The AI assistant is currently unreachable. You can keep shopping normally.", 503);
            }

            // All attempts failed - explain why
            if (lastTemporaryStatus == ParseFailure)
                throw new AiServiceException("The AI assistant could not answer this question. Please try rephrasing it.", 502);
            if (lastTemporaryStatus == 429)
                throw new AiServiceException("The AI assistant is busy right now (free usage limit). Please try again in a minute.", 503);
            if (lastTemporaryStatus != 0)
                throw new AiServiceException("The AI service is overloaded right now. Please try again in a few seconds.", 503);
            if (lastStatus == 401 || lastStatus == 403)
                throw new AiServiceException("The AI assistant is not configured correctly (invalid API key).", 502);
            if (lastStatus == 400 || lastStatus == 404)
                throw new AiServiceException("The AI assistant is not configured correctly (check the model name).", 502);

            throw new AiServiceException("The AI assistant returned an error. Please try again later.", 502);
        }

        private static bool IsTemporary(int status) =>
            status == 429 || status == 500 || status == 502 || status == 503 || status == 504;

        private static string Shorten(string text) =>
            text.Length > 500 ? text.Substring(0, 500) : text;

        private async Task<(int Status, string Body)> SendOnceAsync(AiAssistantOptions opt, string model,
            string bodyJson, CancellationToken token)
        {
            var url = $"{opt.Endpoint.TrimEnd('/')}/{model}:generateContent";
            using var request = new HttpRequestMessage(HttpMethod.Post, url)
            {
                Content = new StringContent(bodyJson, Encoding.UTF8, "application/json")
            };
            request.Headers.Add("x-goog-api-key", opt.ApiKey);

            using var response = await _http.SendAsync(request, token);
            var body = await response.Content.ReadAsStringAsync(token);
            return ((int)response.StatusCode, body);
        }

        private static List<object> BuildContents(string question, List<ChatMessageDto> history, List<Product> products)
        {
            var contents = new List<object>();

            // Previous messages (conversation history), limited in count and length
            foreach (var m in history.TakeLast(6))
            {
                var text = (m.Text ?? "").Trim();
                if (text.Length == 0) continue;
                if (text.Length > 1000) text = text.Substring(0, 1000);

                var role = m.Role == "assistant" ? "model" : "user";
                contents.Add(new { role, parts = new[] { new { text } } });
            }

            var prompt = "STORE CATALOG (JSON):\n" + BuildCatalogJson(products) +
                         "\n\nCUSTOMER QUESTION:\n" + question;
            contents.Add(new { role = "user", parts = new[] { new { text = prompt } } });

            return contents;
        }

        private static string BuildCatalogJson(List<Product> products)
        {
            var catalog = products.Select(p => new
            {
                id = p.Id,
                name = p.Name,
                category = p.Category?.Name,
                regularPrice = p.Price,
                currentPrice = p.CurrentPrice,
                onSale = p.IsDiscountActive,
                stock = p.StockQuantity,
                inStock = p.StockQuantity > 0,
                description = p.Description,
                specifications = p.Specifications ?? ""
            });
            return JsonSerializer.Serialize(catalog);
        }

        // Returns null if the AI answer is not usable (the caller will retry)
        private static AiResult? TryParseResponse(string json, out string rawText)
        {
            rawText = json;
            try
            {
                using var doc = JsonDocument.Parse(json);
                var parts = doc.RootElement
                    .GetProperty("candidates")[0]
                    .GetProperty("content")
                    .GetProperty("parts");

                var sb = new StringBuilder();
                foreach (var part in parts.EnumerateArray())
                {
                    if (part.TryGetProperty("thought", out var thought) && thought.ValueKind == JsonValueKind.True)
                        continue;
                    if (part.TryGetProperty("text", out var text))
                        sb.Append(text.GetString());
                }

                var answerJson = sb.ToString().Trim();
                rawText = answerJson;

                // Keep only the JSON object, even if the model added text or ``` fences around it
                var start = answerJson.IndexOf('{');
                var end = answerJson.LastIndexOf('}');
                if (start < 0 || end <= start)
                    return null;
                answerJson = answerJson.Substring(start, end - start + 1);

                // The "reasoning" field is ignored on purpose - only "answer" reaches the customer
                var result = JsonSerializer.Deserialize<AiResult>(answerJson, ReadOptions);
                if (result == null || string.IsNullOrWhiteSpace(result.Answer))
                    return null;

                result.ProductIds ??= new List<int>();
                result.Type = (result.Type ?? "other").ToLowerInvariant();
                return result;
            }
            catch
            {
                return null;
            }
        }
    }
}