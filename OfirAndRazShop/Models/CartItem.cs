using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace OfirAndRazShop.Models
{
    public class CartItem
    {
        public int Id { get; set; }

        [Required]
        public string UserId { get; set; } = string.Empty;
        public IdentityUser? User { get; set; }

        public int ProductId { get; set; }
        public Product? Product { get; set; }

        [Range(1, 100, ErrorMessage = "Quantity must be between 1 and 100")]
        public int Quantity { get; set; }

        public DateTime AddedAt { get; set; } = DateTime.Now;
    }
}
