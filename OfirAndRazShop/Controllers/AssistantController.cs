using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OfirAndRazShop.Data;
using OfirAndRazShop.Models;
using OfirAndRazShop.Services;
using Microsoft.AspNetCore.RateLimiting;


namespace OfirAndRazShop.Controllers
{
    // Guests and customers can use the assistant
    public class AssistantController : Controller
    {
        private const int MaxRecommendations = 3;
        private const int MaxProductsInPrompt = 40;

        // "under $800", "up to 500 dollars", "עד 300 דולר"
        private static readonly Regex BudgetRegex = new(
            @"(?:under|below|less than|up to|max(?:imum)?|budget(?: of| is)?|עד|מתחת ל|פחות מ)\s*-?\s*(?:\$\s*(?<n>\d[\d,]*(?:\.\d+)?)|(?<n>\d[\d,]*(?:\.\d+)?)\s*(?:\$|dollars?|usd|דולר))",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private readonly ApplicationDbContext _db;
        private readonly GeminiAiService _ai;

        public AssistantController(ApplicationDbContext db, GeminiAiService ai)
        {
            _db = db;
            _ai = ai;
        }

        // POST: /Assistant/Ask   (JSON request -> JSON response)
        [EnableRateLimiting("ai")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Ask([FromBody] ChatRequest? request, CancellationToken cancellationToken)
        {
            if (request == null || !ModelState.IsValid)
                return BadRequest(new { error = "Please type a question between 2 and 500 characters." }); // 400

            var question = request.Question.Trim();

            // 1. Retrieve relevant products from the database (visible products only)
            var products = await GetRelevantProductsAsync(question, cancellationToken);

            // 2. Ask the external AI API (server-side)
            AiResult ai;
            try
            {
                ai = await _ai.AskAsync(question, request.History ?? new List<ChatMessageDto>(), products, cancellationToken);
            }
            catch (AiServiceException ex)
            {
                return StatusCode(ex.StatusCode, new { error = ex.Message }); // 502 / 503 / 504
            }

            // 3. Verify EVERY product id the AI returned against the database
            var ids = ai.ProductIds.Distinct().Take(10).ToList();
            var validProducts = await _db.Products
                .AsNoTracking()
                .Include(p => p.Category)
                .Where(p => ids.Contains(p.Id) && !p.IsHidden && !p.IsDeleted && p.StockQuantity > 0)
                .ToListAsync(cancellationToken);

            var ordered = ids
                .Select(id => validProducts.FirstOrDefault(p => p.Id == id))
                .Where(p => p != null)
                .Select(p => p!)
                .ToList();

            // Extra server-side safety: never recommend over the stated budget
            var budget = ExtractBudget(question);
            if (ai.Type == "recommendation" && budget.HasValue)
                ordered = ordered.Where(p => p.CurrentPrice <= budget.Value).ToList();

            // 4. Build the cards ONLY from database values (never from AI text)
            var response = new ChatResponse
            {
                Answer = ai.Answer.Trim(),
                Type = ai.Type,
                Products = ordered.Take(MaxRecommendations).Select(ToDto).ToList()
            };
            response.NoMatch = ai.Type == "recommendation" && response.Products.Count == 0;

            return Ok(response); // 200
        }

        private async Task<List<Product>> GetRelevantProductsAsync(string question, CancellationToken ct)
        {
            var all = await _db.Products
                .AsNoTracking()
                .Include(p => p.Category)
                .Where(p => !p.IsHidden && !p.IsDeleted)   // hidden/removed products never reach the AI
                .ToListAsync(ct);

            // Small catalog: everything fits in the prompt
            if (all.Count <= MaxProductsInPrompt)
                return all;

            // Bigger catalog: keep the products that share the most words with the question
            var words = Regex.Split(question.ToLowerInvariant(), @"\W+").Where(w => w.Length > 2).ToHashSet();
            return all
                .Select(p => new
                {
                    Product = p,
                    Score = words.Count(w => $"{p.Name} {p.Category?.Name} {p.Description} {p.Specifications}"
                        .ToLowerInvariant().Contains(w))
                })
                .OrderByDescending(x => x.Score)
                .Take(MaxProductsInPrompt)
                .Select(x => x.Product)
                .ToList();
        }

        private static decimal? ExtractBudget(string question)
        {
            var match = BudgetRegex.Match(question);
            if (!match.Success)
                return null;

            var number = match.Groups["n"].Value.Replace(",", "");
            return decimal.TryParse(number, NumberStyles.Number, CultureInfo.InvariantCulture, out var value)
                ? value
                : null;
        }

        private ChatProductDto ToDto(Product p) => new()
        {
            Id = p.Id,
            Name = p.Name,
            Category = p.Category?.Name ?? "",
            Price = p.Price,
            CurrentPrice = p.CurrentPrice,
            OnSale = p.IsDiscountActive,
            Stock = p.StockQuantity,
            Specifications = p.Specifications,
            ImageUrl = p.ImageUrl ?? "/images/no-image.svg",
            Url = Url.Action("Details", "Products", new { id = p.Id }) ?? "#"
        };
    }
}
