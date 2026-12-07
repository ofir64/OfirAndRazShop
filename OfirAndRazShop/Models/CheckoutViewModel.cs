using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using OfirAndRazShop.Services;

namespace OfirAndRazShop.Models
{
    // The data the customer submits on the checkout page
    public class CheckoutForm : IValidatableObject
    {
        // Unique per checkout page - the database rejects a second order with the same id
        public Guid CheckoutId { get; set; }

        // Set only for "Buy Now" (single product). Null = pay for the whole cart.
        public int? ProductId { get; set; }

        [Range(1, 10)]
        public int Quantity { get; set; } = 1;

        // The total the customer saw - used to detect price changes before charging
        public decimal ExpectedTotal { get; set; }

        [Required(ErrorMessage = "Shipping address is required.")]
        [StringLength(200, MinimumLength = 5, ErrorMessage = "Please enter a full shipping address.")]
        [Display(Name = "Shipping address")]
        public string ShippingAddress { get; set; } = string.Empty;

        [Required(ErrorMessage = "Name on card is required.")]
        [StringLength(100, MinimumLength = 2, ErrorMessage = "Please enter the name on the card.")]
        [Display(Name = "Name on card")]
        public string CardholderName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Card number is required.")]
        [Display(Name = "Card number")]
        public string CardNumber { get; set; } = string.Empty;

        [Required(ErrorMessage = "Expiry date is required.")]
        [RegularExpression(@"^(0[1-9]|1[0-2])\/\d{2}$", ErrorMessage = "Use the format MM/YY.")]
        [Display(Name = "Expiry (MM/YY)")]
        public string Expiry { get; set; } = string.Empty;

        [Required(ErrorMessage = "CVV is required.")]
        [RegularExpression(@"^\d{3,4}$", ErrorMessage = "CVV must be 3 or 4 digits.")]
        [Display(Name = "CVV")]
        public string Cvv { get; set; } = string.Empty;

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            var digits = PaymentSimulator.OnlyDigits(CardNumber);
            bool onlyAllowedChars = CardNumber.All(c => char.IsDigit(c) || c == ' ' || c == '-');

            if (!onlyAllowedChars || digits.Length < 13 || digits.Length > 19 || !PaymentSimulator.IsValidLuhn(digits))
                yield return new ValidationResult("Card number is not valid.", new[] { nameof(CardNumber) });

            if (Regex.IsMatch(Expiry ?? "", @"^(0[1-9]|1[0-2])\/\d{2}$"))
            {
                int month = int.Parse(Expiry!.Substring(0, 2));
                int year = 2000 + int.Parse(Expiry.Substring(3, 2));
                var firstDayAfterExpiry = new DateTime(year, month, 1).AddMonths(1);
                if (firstDayAfterExpiry <= DateTime.Now)
                    yield return new ValidationResult("This card has expired.", new[] { nameof(Expiry) });
            }
        }
    }

    // Everything the checkout page shows
    public class CheckoutViewModel
    {
        public CheckoutForm Form { get; set; } = new();
        public List<CartLine> Lines { get; set; } = new();

        public decimal Subtotal => Lines.Sum(l => l.Product.Price * l.Quantity);
        public decimal Discount => Lines.Sum(l => l.DiscountPerUnit * l.Quantity);
        public decimal Total => Lines.Sum(l => l.LineTotal);
    }
}
