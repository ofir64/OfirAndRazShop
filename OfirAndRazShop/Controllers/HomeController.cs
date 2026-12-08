using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OfirAndRazShop.Data;
using OfirAndRazShop.Models;

namespace OfirAndRazShop.Controllers
{
    public class HomeController : Controller
    {
        private readonly ApplicationDbContext _db;

        public HomeController(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task<IActionResult> Index()
        {
            var now = DateTime.Now;

            var vm = new HomeViewModel
            {
                // Count comes from the database - changes when products are added/removed
                ProductCount = await _db.Products.CountAsync(p => !p.IsHidden && !p.IsDeleted),

                Categories = await _db.Categories
                    .OrderBy(c => c.Name)
                    .Select(c => new CategorySummary
                    {
                        Id = c.Id,
                        Name = c.Name,
                        Description = c.Description,
                        ProductCount = c.Products.Count(p => !p.IsHidden && !p.IsDeleted)
                    })
                    .ToListAsync(),

                OnSale = await _db.Products
                    .Include(p => p.Category)
                    .Where(p => !p.IsHidden && !p.IsDeleted &&
                                p.DiscountPrice != null && p.DiscountStart <= now && p.DiscountEnd >= now)
                    .Take(4)
                    .ToListAsync(),

                // Best sellers = most units sold (orders exist only after successful payment)
                BestSellers = await _db.Products
                    .Include(p => p.Category)
                    .Where(p => !p.IsHidden && !p.IsDeleted)
                    .OrderByDescending(p => _db.OrderItems.Where(oi => oi.ProductId == p.Id).Sum(oi => (int?)oi.Quantity) ?? 0)
                    .ThenBy(p => p.Name)
                    .Take(4)
                    .ToListAsync()
            };

            return View(vm);
        }

        public IActionResult Privacy()
        {
            return View();
        }

        // Friendly page for HTTP status codes (404, 403, ...)
        public IActionResult HttpStatus(int code)
        {
            ViewBag.Code = code;
            ViewBag.Message = code switch
            {
                404 => "Sorry, the page or product you are looking for does not exist or is no longer available.",
                403 => "You do not have permission to access this page.",
                400 => "The request was invalid.",
                _ => "Something went wrong. Please try again."
            };
            return View();
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}