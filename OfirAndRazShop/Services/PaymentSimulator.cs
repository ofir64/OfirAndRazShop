namespace OfirAndRazShop.Services
{
    public record PaymentResult(bool Approved, string Message);

    // Simulated payment - predictable so it can be demonstrated at the project defense.
    //   Card ending in 0002 -> declined
    //   Card ending in 9995 -> insufficient funds
    //   Any other valid card number (e.g. 4242 4242 4242 4242) -> approved
    // Card details are never stored.
    public static class PaymentSimulator
    {
        public static PaymentResult Charge(string cardNumber, decimal amount)
        {
            var digits = OnlyDigits(cardNumber);

            if (digits.EndsWith("0002"))
                return new PaymentResult(false, "Payment declined by the card issuer. Your card was not charged.");

            if (digits.EndsWith("9995"))
                return new PaymentResult(false, "Payment failed: insufficient funds. Your card was not charged.");

            return new PaymentResult(true, $"Payment of {amount:C} approved.");
        }

        public static string OnlyDigits(string value) =>
            new string((value ?? string.Empty).Where(char.IsDigit).ToArray());

        // Standard Luhn check used by real card numbers
        public static bool IsValidLuhn(string digits)
        {
            int sum = 0;
            bool doubleIt = false;
            for (int i = digits.Length - 1; i >= 0; i--)
            {
                int d = digits[i] - '0';
                if (doubleIt)
                {
                    d *= 2;
                    if (d > 9) d -= 9;
                }
                sum += d;
                doubleIt = !doubleIt;
            }
            return sum % 10 == 0;
        }
    }
}
