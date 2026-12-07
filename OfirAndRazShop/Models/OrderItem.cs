using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace OfirAndRazShop.Models
{
    public class OrderItem
    {
        public int Id { get; set; }

        public int OrderId { get; set; }
        public Order? Order { get; set; }

        public int ProductId { get; set; }
        public Product? Product { get; set; }

        // Snapshot at purchase time - stays correct even if the product changes later
        [Required]
        [StringLength(100)]
        public string ProductName { get; set; } = string.Empty;

        [Column(TypeName = "decimal(18,2)")]
        public decimal UnitPrice { get; set; }      // price actually paid

        [Column(TypeName = "decimal(18,2)")]
        public decimal OriginalPrice { get; set; }  // price before discount

        public int Quantity { get; set; }

        [NotMapped]
        public decimal Subtotal => UnitPrice * Quantity;
    }
}