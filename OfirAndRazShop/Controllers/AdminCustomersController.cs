using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OfirAndRazShop.Data;
using OfirAndRazShop.Models;

namespace OfirAndRazShop.Controllers
{
    [Authorize(Roles = DbSeeder.AdminRole)]
    public class AdminCustomersController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly UserManager<IdentityUser> _userManager;

        public AdminCustomersController(ApplicationDbContext db, UserManager<IdentityUser> userManager)
        {
            _db = db;
            _userManager = userManager;
        }

        // GET: /AdminCustomers
        public async Task<IActionResult> Index(string? search)
        {
            var customers = (await _userManager.GetUsersInRoleAsync(DbSeeder.CustomerRole)).ToList();

            if (!string.IsNullOrWhiteSpace(search))
                customers = customers
                    .Where(c => (c.Email ?? "").Contains(search.Trim(), StringComparison.OrdinalIgnoreCase))
                    .ToList();

            var ids = customers.Select(c => c.Id).ToList();

            var stats = await _db.Orders
                .Where(o => ids.Contains(o.UserId))
                .GroupBy(o => o.UserId)
                .Select(g => new
                {
                    UserId = g.Key,
                    Count = g.Count(),
                    Total = g.Sum(o => o.TotalAmount),
                    Last = g.Max(o => o.CreatedAt)
                })
                .ToDictionaryAsync(x => x.UserId);

            var model = customers
                .Select(c => new CustomerSummary
                {
                    Id = c.Id,
                    Email = c.Email ?? c.UserName ?? "",
                    OrderCount = stats.TryGetValue(c.Id, out var s) ? s.Count : 0,
                    TotalSpent = stats.TryGetValue(c.Id, out var s2) ? s2.Total : 0,
                    LastOrder = stats.TryGetValue(c.Id, out var s3) ? s3.Last : null
                })
                .OrderByDescending(c => c.LastOrder)
                .ThenBy(c => c.Email)
                .ToList();

            ViewBag.Search = search;
            return View(model);
        }

        // GET: /AdminCustomers/Details/{userId}
        public async Task<IActionResult> Details(string id)
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null || !await _userManager.IsInRoleAsync(user, DbSeeder.CustomerRole))
                return NotFound();

            var orders = await _db.Orders
                .Include(o => o.Items)
                .Where(o => o.UserId == id)
                .OrderByDescending(o => o.CreatedAt)
                .ToListAsync();

            return View(new CustomerDetailsViewModel
            {
                Id = user.Id,
                Email = user.Email ?? user.UserName ?? "",
                Orders = orders
            });
        }
    }
}
