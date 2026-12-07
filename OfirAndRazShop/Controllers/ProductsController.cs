using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OfirAndRazShop.Data;
using OfirAndRazShop.Models;

namespace OfirAndRazShop.Controllers
{
    public class ProductsController : Controller
    {
        private readonly ApplicationDbContext _db;

        public ProductsController(ApplicationDbContext db)
        {
            _db = db;
        }

        // GET: /Products?search=...&categoryId=...&minPrice=...&maxPrice=...&inStockOnly=true&onSaleOnly=true&sort=price_asc
        [HttpGet]
        public async Task<IActionResult> Index(string? search, int? categoryId, decimal? minPrice,
            decimal? maxPrice, bool inStockOnly = false, bool onSaleOnly = false, string? sort = null)
        {
            var vm = new ProductListViewModel
            {
                Search = search,
                CategoryId = categoryId,
                MinPrice = minPrice,
                MaxPrice = maxPrice,
                InStockOnly = inStockOnly,
                OnSaleOnly = onSaleOnly,
                Sort = sort,
                Categories = await _db.Categories.OrderBy(c => c.Name).ToListAsync()
            };

            // ----- Validate price range -----
            if (minPrice < 0 || maxPrice < 0)
            {
                vm.ErrorMessage = "Price range cannot be negative. The price filter was ignored.";
                minPrice = maxPrice = null;
            }
            else if (minPrice.HasValue && maxPrice.HasValue && minPrice > maxPrice)
            {
                vm.ErrorMessage = "Minimum price cannot be greater than maximum price. The price filter was ignored.";
                minPrice = maxPrice = null;
            }

            var now = DateTime.Now;

            // Only visible products ever reach the catalog
            var query = _db.Products
                .Include(p => p.Category)
                .Where(p => !p.IsHidden && !p.IsDeleted);

            // ----- Search: name, description, specifications, category -----
            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();
                query = query.Where(p =>
                    p.Name.Contains(term) ||
                    p.Description.Contains(term) ||
                    (p.Specifications != null && p.Specifications.Contains(term)) ||
                    p.Category!.Name.Contains(term));
            }

            // ----- Filters -----
            if (categoryId.HasValue)
                query = query.Where(p => p.CategoryId == categoryId.Value);

            if (inStockOnly)
                query = query.Where(p => p.StockQuantity > 0);

            if (onSaleOnly)
                query = query.Where(p => p.DiscountPrice != null && p.DiscountStart <= now && p.DiscountEnd >= now);

            // Price filters use the CURRENT price (discount price if a discount is active)
            if (minPrice.HasValue)
                query = query.Where(p =>
                    (p.DiscountPrice != null && p.DiscountStart <= now && p.DiscountEnd >= now
                        ? p.DiscountPrice.Value : p.Price) >= minPrice.Value);

            if (maxPrice.HasValue)
                query = query.Where(p =>
                    (p.DiscountPrice != null && p.DiscountStart <= now && p.DiscountEnd >= now
                        ? p.DiscountPrice.Value : p.Price) <= maxPrice.Value);

            // ----- Sorting -----
            query = sort switch
            {
                "price_asc" => query.OrderBy(p =>
                    p.DiscountPrice != null && p.DiscountStart <= now && p.DiscountEnd >= now
                        ? p.DiscountPrice.Value : p.Price),

                "price_desc" => query.OrderByDescending(p =>
                    p.DiscountPrice != null && p.DiscountStart <= now && p.DiscountEnd >= now
                        ? p.DiscountPrice.Value : p.Price),

                // Popularity = total quantity sold. Orders are only created after a
                // successful payment, so every OrderItem counts (any delivery status).
                "popular" => query.OrderByDescending(p =>
                    _db.OrderItems.Where(oi => oi.ProductId == p.Id).Sum(oi => (int?)oi.Quantity) ?? 0),

                _ => query.OrderBy(p => p.Category!.Name).ThenBy(p => p.Name)
            };

            vm.Products = await query.ToListAsync();
            return View(vm);
        }

        // GET: /Products/Details/5
        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var product = await _db.Products
                .Include(p => p.Category)
                .FirstOrDefaultAsync(p => p.Id == id && !p.IsHidden && !p.IsDeleted);

            if (product == null)
                return NotFound(); // -> HTTP 404, shown by our status-code page

            return View(product);
        }
    }
}
