using System.ComponentModel.DataAnnotations;

namespace OfirAndRazShop.Models
{
    // ----- Browser -> Server -----
    public class ChatMessageDto
    {
        public string Role { get; set; } = "user";   // "user" or "assistant"
        public string Text { get; set; } = string.Empty;
    }

    public class ChatRequest
    {
        [Required(ErrorMessage = "Please type a question.")]
        [StringLength(500, MinimumLength = 2, ErrorMessage = "Questions must be between 2 and 500 characters.")]
        public string Question { get; set; } = string.Empty;

        public List<ChatMessageDto>? History { get; set; }
    }

    // ----- Server -> Browser -----
    public class ChatProductDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public decimal Price { get; set; }
        public decimal CurrentPrice { get; set; }
        public bool OnSale { get; set; }
        public int Stock { get; set; }
        public string? Specifications { get; set; }
        public string ImageUrl { get; set; } = string.Empty;
        public string Url { get; set; } = string.Empty;
    }

    public class ChatResponse
    {
        public string Answer { get; set; } = string.Empty;
        public string Type { get; set; } = "other";
        public bool NoMatch { get; set; }
        public List<ChatProductDto> Products { get; set; } = new();
    }

    // ----- What we expect the AI to return -----
    public class AiResult
    {
        public string Type { get; set; } = "other";      // recommendation | comparison | info | other
        public string Answer { get; set; } = string.Empty;
        public List<int> ProductIds { get; set; } = new();
    }
}
