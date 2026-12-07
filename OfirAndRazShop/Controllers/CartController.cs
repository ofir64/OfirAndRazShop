using Microsoft.AspNetCore.Mvc;
using OfirAndRazShop.Data;
using OfirAndRazShop.Services;

namespace OfirAndRazShop.Controllers
{
    public class CartController : Controller
    {
        private const string AdminMessage = "Administrator accounts cannot shop. Please log in with a customer account.";
        private readonly CartService _cart;

        public CartController(CartService cart)
        {
            _cart = cart;
        }

        // GET: /Cart
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var lines = await _cart.GetLinesAsync();
            return View(lines);
        }

        // POST: /Cart/Add
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Add(int productId, int quantity = 1)
        {
            if (User.IsInRole(DbSeeder.AdminRole))
            {
                TempData["Error"] = AdminMessage;
                return RedirectToAction("Index", "Products");
            }

            var error = await _cart.AddAsync(productId, quantity);
            if (error != null)
            {
                TempData["Error"] = error;
                return RedirectToAction("Index", "Products");
            }

            TempData["Success"] = "The product was added to your cart.";
            return RedirectToAction(nameof(Index));
        }

        // POST: /Cart/Update
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Update(int productId, int quantity)
        {
            var error = await _cart.UpdateAsync(productId, quantity);
            if (error != null)
                TempData["Error"] = error;
            else
                TempData["Success"] = "Quantity updated.";

            return RedirectToAction(nameof(Index));
        }

        // POST: /Cart/Remove
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Remove(int productId)
        {
            await _cart.RemoveAsync(productId);
            TempData["Success"] = "The item was removed from your cart.";
            return RedirectToAction(nameof(Index));
        }

        // POST: /Cart/Clear
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Clear()
        {
            await _cart.ClearAsync();
            TempData["Success"] = "Your cart is now empty.";
            return RedirectToAction(nameof(Index));
        }
    }
}
