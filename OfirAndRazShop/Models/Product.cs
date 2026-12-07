using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace OfirAndRazShop.Models
{
    public class Product : IValidatableObject
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Product name is required")]
        [StringLength(100)]
        public string Name { get; set; } = string.Empty;

        [Required(ErrorMessage = "Description is required")]
        [StringLength(2000)]
        public string Description { get; set; } = string.Empty;

        [Display(Name = "Image URL")]
        [StringLength(500)]
        public string? ImageUrl { get; set; }

        [Display(Name = "Category")]
        [Range(1, int.MaxValue, ErrorMessage = "Please choose a category")]
        public int CategoryId { get; set; }
        public Category? Category { get; set; }

        [Range(0.01, 1000000, ErrorMessage = "Price must be greater than 0")]
        [Column(TypeName = "decimal(18,2)")]
        public decimal Price { get; set; }

        [Display(Name = "Stock")]
        [Range(0, int.MaxValue, ErrorMessage = "Stock quantity cannot be negative")]
        public int StockQuantity { get; set; }

        // Free text, e.g. "RAM: 16 GB; Storage: 512 GB SSD; Screen: 15.6 inch"
        [StringLength(4000)]
        public string? Specifications { get; set; }

        // ----- Discount -----
        [Display(Name = "Discount price")]
        [Column(TypeName = "decimal(18,2)")]
        public decimal? DiscountPrice { get; set; }

        [Display(Name = "Discount start")]
        public DateTime? DiscountStart { get; set; }

        [Display(Name = "Discount end")]
        public DateTime? DiscountEnd { get; set; }

        // ----- Visibility -----
        public bool IsHidden { get; set; }   // admin hid it temporarily
        public bool IsDeleted { get; set; }  // soft delete - keeps old orders intact

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        // ----- Calculated (not stored in DB) -----
        [NotMapped]
        public bool IsDiscountActive =>
            DiscountPrice.HasValue && DiscountStart.HasValue && DiscountEnd.HasValue &&
            DateTime.Now >= DiscountStart.Value && DateTime.Now <= DiscountEnd.Value;

        [NotMapped]
        public decimal CurrentPrice => IsDiscountActive ? DiscountPrice!.Value : Price;

        [NotMapped]
        public bool IsVisible => !IsHidden && !IsDeleted;

        [NotMapped]
        public bool IsAvailable => IsVisible && StockQuantity > 0;

        // Server-side discount rules
        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            bool anyDiscountField = DiscountPrice.HasValue || DiscountStart.HasValue || DiscountEnd.HasValue;
            if (!anyDiscountField)
                yield break;

            if (!DiscountPrice.HasValue || !DiscountStart.HasValue || !DiscountEnd.HasValue)
            {
                yield return new ValidationResult(
                    "A discount needs a price, a start date and an end date.",
                    new[] { nameof(DiscountPrice) });
                yield break;
            }

            if (DiscountPrice.Value <= 0 || DiscountPrice.Value >= Price)
                yield return new ValidationResult(
                    "Discount price must be greater than 0 and lower than the regular price.",
                    new[] { nameof(DiscountPrice) });

            if (DiscountEnd.Value <= DiscountStart.Value)
                yield return new ValidationResult(
                    "Discount end date must be after the start date.",
                    new[] { nameof(DiscountEnd) });
            else if ((DiscountEnd.Value - DiscountStart.Value).TotalDays > 7)
                yield return new ValidationResult(
                    "A discount can last at most 7 days.",
                    new[] { nameof(DiscountEnd) });
        }
    }
}