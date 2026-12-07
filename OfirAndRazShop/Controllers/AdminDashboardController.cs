using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OfirAndRazShop.Data;
using OfirAndRazShop.Models;

namespace OfirAndRazShop.Controllers
{
    [Authorize(Roles = DbSeeder.AdminRole)]
    public class AdminDashboardController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly UserManager<IdentityUser> _userManager;

        public AdminDashboardController(ApplicationDbContext db, UserManager<IdentityUser> userManager)
        {
            _db = db;
            _userManager = userManager;
        }

        // GET: /AdminDashboard
        public async Task<IActionResult> Index()
        {
            var vm = new AdminDashboardViewModel
            {
                VisibleProducts = await _db.Products.CountAsync(p => !p.IsHidden && !p.IsDeleted),
                HiddenProducts = await _db.Products.CountAsync(p => p.IsHidden && !p.IsDeleted),
                CustomerCount = (await _userManager.GetUsersInRoleAsync(DbSeeder.CustomerRole)).Count,
                TotalRevenue = await _db.Orders.SumAsync(o => (decimal?)o.TotalAmount) ?? 0,

                OrdersByStatus = await _db.Orders
                    .GroupBy(o => o.Status)
                    .Select(g => new { Status = g.Key, Count = g.Count() })
                    .ToDictionaryAsync(x => x.Status, x => x.Count),

                LowStock = await _db.Products
                    .Include(p => p.Category)
                    .Where(p => !p.IsDeleted && p.StockQuantity < 5)
                    .OrderBy(p => p.StockQuantity)
                    .Take(8)
                    .ToListAsync(),

                RecentOrders = await _db.Orders
                    .Include(o => o.User)
                    .OrderByDescending(o => o.CreatedAt)
                    .Take(5)
                    .ToListAsync()
            };

            return View(vm);
        }
    }
}