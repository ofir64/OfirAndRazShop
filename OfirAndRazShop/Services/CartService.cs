using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OfirAndRazShop.Data;
using OfirAndRazShop.Models;

namespace OfirAndRazShop.Services
{
    // One row in the cart, with prices calculated from the CURRENT database values
    public class CartLine
    {
        public Product Product { get; set; } = null!;
        public int Quantity { get; set; }

        public decimal UnitPrice => Product.CurrentPrice;
        public decimal DiscountPerUnit => Product.Price - Product.CurrentPrice;
        public decimal LineTotal => UnitPrice * Quantity;
        public bool IsAvailable => Product.IsAvailable && Quantity <= Product.StockQuantity;
    }

    // Guests: cart is kept in the Session. Logged-in users: cart is kept in the database.
    public class CartService
    {
        private const string SessionKey = "GuestCart";
        public const int MaxQuantityPerItem = 10;

        private readonly ApplicationDbContext _db;
        private readonly IHttpContextAccessor _http;

        public CartService(ApplicationDbContext db, IHttpContextAccessor http)
        {
            _db = db;
            _http = http;
        }

        private ISession Session => _http.HttpContext!.Session;
        private string? UserId => _http.HttpContext!.User.FindFirstValue(ClaimTypes.NameIdentifier);

        // ---------- Public API ----------

        public async Task<List<CartLine>> GetLinesAsync()
        {
            Dictionary<int, int> quantities;

            if (UserId is string userId)
            {
                await MergeGuestCartAsync(userId);
                quantities = await _db.CartItems
                    .Where(c => c.UserId == userId)
                    .ToDictionaryAsync(c => c.ProductId, c => c.Quantity);
            }
            else
            {
                quantities = ReadSessionCart();
            }

            if (quantities.Count == 0)
                return new List<CartLine>();

            var ids = quantities.Keys.ToList();
            var products = await _db.Products
                .Include(p => p.Category)
                .Where(p => ids.Contains(p.Id))
                .ToListAsync();

            return products
                .Select(p => new CartLine { Product = p, Quantity = quantities[p.Id] })
                .OrderBy(l => l.Product.Name)
                .ToList();
        }

        public async Task<int> GetCountAsync()
        {
            if (UserId is string userId)
            {
                await MergeGuestCartAsync(userId);
                return await _db.CartItems.Where(c => c.UserId == userId).SumAsync(c => c.Quantity);
            }
            return ReadSessionCart().Values.Sum();
        }

        // Returns an error message, or null when successful
        public async Task<string?> AddAsync(int productId, int quantity)
        {
            if (quantity < 1 || quantity > MaxQuantityPerItem)
                return $"Quantity must be between 1 and {MaxQuantityPerItem}.";

            var product = await _db.Products.FirstOrDefaultAsync(p => p.Id == productId);
            if (product == null || !product.IsVisible)
                return "This product is not available.";
            if (product.StockQuantity == 0)
                return $"\"{product.Name}\" is out of stock.";

            var current = await GetQuantityAsync(productId);
            var newQuantity = current + quantity;

            if (newQuantity > product.StockQuantity)
                return $"Only {product.StockQuantity} units of \"{product.Name}\" are in stock (you already have {current} in your cart).";
            if (newQuantity > MaxQuantityPerItem)
                return $"You can buy at most {MaxQuantityPerItem} units of the same product.";

            await SetQuantityAsync(productId, newQuantity);
            return null;
        }

        public async Task<string?> UpdateAsync(int productId, int quantity)
        {
            if (quantity < 1 || quantity > MaxQuantityPerItem)
                return $"Quantity must be between 1 and {MaxQuantityPerItem}.";

            if (await GetQuantityAsync(productId) == 0)
                return "This product is not in your cart.";

            var product = await _db.Products.FirstOrDefaultAsync(p => p.Id == productId);
            if (product == null || !product.IsVisible)
                return "This product is no longer available. Please remove it from your cart.";
            if (quantity > product.StockQuantity)
                return $"Only {product.StockQuantity} units of \"{product.Name}\" are in stock.";

            await SetQuantityAsync(productId, quantity);
            return null;
        }

        public Task RemoveAsync(int productId) => SetQuantityAsync(productId, 0);

        public async Task ClearAsync()
        {
            if (UserId is string userId)
                await _db.CartItems.Where(c => c.UserId == userId).ExecuteDeleteAsync();
            else
                Session.Remove(SessionKey);
        }

        // ---------- Internal helpers ----------

        private async Task<int> GetQuantityAsync(int productId)
        {
            if (UserId is string userId)
            {
                await MergeGuestCartAsync(userId);
                return await _db.CartItems
                    .Where(c => c.UserId == userId && c.ProductId == productId)
                    .Select(c => c.Quantity)
                    .FirstOrDefaultAsync();
            }
            return ReadSessionCart().GetValueOrDefault(productId);
        }

        private async Task SetQuantityAsync(int productId, int quantity)
        {
            if (UserId is string userId)
            {
                var item = await _db.CartItems.FirstOrDefaultAsync(c => c.UserId == userId && c.ProductId == productId);

                if (quantity <= 0)
                {
                    if (item != null)
                        _db.CartItems.Remove(item);
                }
                else if (item == null)
                {
                    _db.CartItems.Add(new CartItem { UserId = userId, ProductId = productId, Quantity = quantity });
                }
                else
                {
                    item.Quantity = quantity;
                }

                await _db.SaveChangesAsync();
            }
            else
            {
                var cart = ReadSessionCart();
                if (quantity <= 0)
                    cart.Remove(productId);
                else
                    cart[productId] = quantity;
                WriteSessionCart(cart);
            }
        }

        // After login, move the guest (session) cart into the user's database cart
        private async Task MergeGuestCartAsync(string userId)
        {
            var guestCart = ReadSessionCart();
            if (guestCart.Count == 0)
                return;

            foreach (var (productId, quantity) in guestCart)
            {
                var item = await _db.CartItems.FirstOrDefaultAsync(c => c.UserId == userId && c.ProductId == productId);
                if (item == null)
                    _db.CartItems.Add(new CartItem
                    {
                        UserId = userId,
                        ProductId = productId,
                        Quantity = Math.Min(quantity, MaxQuantityPerItem)
                    });
                else
                    item.Quantity = Math.Min(item.Quantity + quantity, MaxQuantityPerItem);
            }

            await _db.SaveChangesAsync();
            Session.Remove(SessionKey);
        }

        private Dictionary<int, int> ReadSessionCart()
        {
            var json = Session.GetString(SessionKey);
            return string.IsNullOrEmpty(json)
                ? new Dictionary<int, int>()
                : JsonSerializer.Deserialize<Dictionary<int, int>>(json) ?? new Dictionary<int, int>();
        }

        private void WriteSessionCart(Dictionary<int, int> cart)
        {
            Session.SetString(SessionKey, JsonSerializer.Serialize(cart));
        }
    }
}
