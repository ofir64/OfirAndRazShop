using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OfirAndRazShop.Data;
using OfirAndRazShop.Models;
using OfirAndRazShop.Services;

namespace OfirAndRazShop.Controllers
{
    [RequireHttps]                                  // payment requests only over HTTPS
    [Authorize(Roles = DbSeeder.CustomerRole)]      // only logged-in customers can pay
    public class CheckoutController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly CartService _cart;
        private readonly UserManager<IdentityUser> _userManager;

        public CheckoutController(ApplicationDbContext db, CartService cart, UserManager<IdentityUser> userManager)
        {
            _db = db;
            _cart = cart;
            _userManager = userManager;
        }

        // POST: /Checkout/BuyNow  (from the product card / details page)
        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public IActionResult BuyNow(int productId, int quantity = 1)
        {
            var checkoutUrl = Url.Action(nameof(Index), new { productId, quantity })!;

            if (!(User.Identity?.IsAuthenticated ?? false))
            {
                TempData["Error"] = "Please log in to complete your purchase.";
                return RedirectToPage("/Account/Login", new { area = "Identity", returnUrl = checkoutUrl });
            }

            if (User.IsInRole(DbSeeder.AdminRole))
            {
                TempData["Error"] = "Administrator accounts cannot shop. Please log in with a customer account.";
                return RedirectToAction("Details", "Products", new { id = productId });
            }

            return Redirect(checkoutUrl);
        }

        // GET: /Checkout            -> pay for the cart
        // GET: /Checkout?productId=5&quantity=1  -> Buy Now
        [HttpGet]
        public async Task<IActionResult> Index(int? productId, int quantity = 1)
        {
            var (lines, error) = await BuildLinesAsync(productId, quantity);
            error ??= ValidateLines(lines);

            if (error != null)
            {
                TempData["Error"] = error;
                return productId.HasValue
                    ? RedirectToAction("Index", "Products")
                    : RedirectToAction("Index", "Cart");
            }

            var vm = new CheckoutViewModel
            {
                Lines = lines,
                Form = new CheckoutForm
                {
                    CheckoutId = Guid.NewGuid(),
                    ProductId = productId,
                    Quantity = quantity,
                    ExpectedTotal = lines.Sum(l => l.LineTotal)
                }
            };
            return View(vm);
        }

        // POST: /Checkout/Confirm
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Confirm([Bind(Prefix = "Form")] CheckoutForm form)
        {
            var userId = _userManager.GetUserId(User)!;

            if (form.CheckoutId == Guid.Empty)
            {
                TempData["Error"] = "Invalid checkout. Please start again.";
                return RedirectToAction("Index", "Cart");
            }

            // 1. Was this checkout already completed? (double-click, refresh, back button)
            //    -> show the existing order, never create a second one
            var existingOrderId = await FindOrderIdAsync(form.CheckoutId, userId);
            if (existingOrderId != null)
            {
                TempData["Success"] = "This payment was already processed. Here is your order.";
                return RedirectToAction("Details", "Orders", new { id = existingOrderId });
            }

            // 2. Recalculate everything from the database - never trust prices from the browser
            var (lines, buildError) = await BuildLinesAsync(form.ProductId, form.Quantity);
            if (buildError != null)
            {
                TempData["Error"] = buildError;
                return RedirectToAction("Index", "Cart");
            }

            var stockProblem = ValidateLines(lines);
            if (stockProblem != null)
                ModelState.AddModelError(string.Empty, stockProblem);

            var total = lines.Sum(l => l.LineTotal);
            if (stockProblem == null && total != form.ExpectedTotal)
            {
                ModelState.AddModelError(string.Empty,
                    $"Prices changed since you opened the checkout. The new total is {total:C}. Please review and confirm again.");
                form.ExpectedTotal = total;
                ModelState.Remove("Form.ExpectedTotal");
            }

            if (!ModelState.IsValid)
                return View("Index", new CheckoutViewModel { Form = form, Lines = lines });

            // 3. ONE database transaction: reserve stock -> charge -> create order
            await using var transaction = await _db.Database.BeginTransactionAsync();
            try
            {
                foreach (var line in lines)
                {
                    var productId = line.Product.Id;
                    var qty = line.Quantity;

                    // Atomic conditional update - succeeds only if enough stock is still there:
                    // UPDATE Products SET StockQuantity = StockQuantity - @qty
                    // WHERE Id = @id AND StockQuantity >= @qty AND IsHidden = 0 AND IsDeleted = 0
                    var updated = await _db.Products
                        .Where(p => p.Id == productId && p.StockQuantity >= qty && !p.IsHidden && !p.IsDeleted)
                        .ExecuteUpdateAsync(s => s.SetProperty(p => p.StockQuantity, p => p.StockQuantity - qty));

                    if (updated == 0)
                    {
                        await transaction.RollbackAsync();
                        return await RedisplayAsync(form,
                            $"Sorry, \"{line.Product.Name}\" just sold out or does not have enough stock. Your card was not charged.");
                    }
                }

                // Simulated payment. If it fails -> rollback, so stock is NOT reduced.
                var payment = PaymentSimulator.Charge(form.CardNumber, total);
                if (!payment.Approved)
                {
                    await transaction.RollbackAsync();
                    return await RedisplayAsync(form, payment.Message);
                }

                var order = new Order
                {
                    UserId = userId,
                    CheckoutId = form.CheckoutId,
                    CreatedAt = DateTime.Now,
                    Status = OrderStatus.Pending,
                    TotalAmount = total,
                    ShippingAddress = form.ShippingAddress.Trim(),
                    Items = lines.Select(l => new OrderItem
                    {
                        ProductId = l.Product.Id,
                        ProductName = l.Product.Name,
                        UnitPrice = l.UnitPrice,
                        OriginalPrice = l.Product.Price,
                        Quantity = l.Quantity
                    }).ToList()
                };

                _db.Orders.Add(order);
                await _db.SaveChangesAsync();   // fails here if this CheckoutId already exists

                // Paid for the cart -> empty it. (Buy Now leaves the cart untouched.)
                if (form.ProductId == null)
                    await _db.CartItems.Where(c => c.UserId == userId).ExecuteDeleteAsync();

                await transaction.CommitAsync();

                TempData["Success"] = $"{payment.Message} Your order #{order.Id} was placed.";
                return RedirectToAction("Details", "Orders", new { id = order.Id });
            }
            catch (DbUpdateException)
            {
                // Most likely a second submit with the same CheckoutId (unique index violation)
                await transaction.RollbackAsync();
                _db.ChangeTracker.Clear();

                var orderId = await FindOrderIdAsync(form.CheckoutId, userId);
                if (orderId != null)
                {
                    TempData["Success"] = "This payment was already processed. Here is your order.";
                    return RedirectToAction("Details", "Orders", new { id = orderId });
                }

                TempData["Error"] = "We could not complete your order. Your card was not charged. Please try again.";
                return RedirectToAction("Index", "Cart");
            }
        }

        // ---------- Helpers ----------

        private async Task<(List<CartLine> Lines, string? Error)> BuildLinesAsync(int? productId, int quantity)
        {
            if (productId.HasValue)
            {
                if (quantity < 1 || quantity > CartService.MaxQuantityPerItem)
                    return (new List<CartLine>(), $"Quantity must be between 1 and {CartService.MaxQuantityPerItem}.");

                var product = await _db.Products
                    .Include(p => p.Category)
                    .FirstOrDefaultAsync(p => p.Id == productId.Value);

                if (product == null || !product.IsVisible)
                    return (new List<CartLine>(), "This product is not available.");

                return (new List<CartLine> { new CartLine { Product = product, Quantity = quantity } }, null);
            }

            var lines = await _cart.GetLinesAsync();
            return lines.Count == 0 ? (lines, "Your cart is empty.") : (lines, null);
        }

        private static string? ValidateLines(List<CartLine> lines)
        {
            foreach (var l in lines)
            {
                if (!l.Product.IsVisible)
                    return $"\"{l.Product.Name}\" is no longer available. Please remove it from your cart.";
                if (l.Product.StockQuantity == 0)
                    return $"\"{l.Product.Name}\" is out of stock.";
                if (l.Quantity > l.Product.StockQuantity)
                    return $"Only {l.Product.StockQuantity} units of \"{l.Product.Name}\" are left (you requested {l.Quantity}).";
            }
            return null;
        }

        private async Task<IActionResult> RedisplayAsync(CheckoutForm form, string error)
        {
            _db.ChangeTracker.Clear(); // forget cached values - read fresh stock and prices
            var (lines, _) = await BuildLinesAsync(form.ProductId, form.Quantity);

            form.ExpectedTotal = lines.Sum(l => l.LineTotal);
            ModelState.Remove("Form.ExpectedTotal");
            ModelState.AddModelError(string.Empty, error);

            return View("Index", new CheckoutViewModel { Form = form, Lines = lines });
        }

        private Task<int?> FindOrderIdAsync(Guid checkoutId, string userId) =>
            _db.Orders
                .Where(o => o.CheckoutId == checkoutId && o.UserId == userId)
                .Select(o => (int?)o.Id)
                .FirstOrDefaultAsync();
    }
}
