using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OfirAndRazShop.Data;
using OfirAndRazShop.Models;

namespace OfirAndRazShop.Controllers
{
    [Authorize(Roles = DbSeeder.AdminRole)]
    public class AdminOrdersController : Controller
    {
        private readonly ApplicationDbContext _db;

        public AdminOrdersController(ApplicationDbContext db)
        {
            _db = db;
        }

        // GET: /AdminOrders?status=Pending&search=12
        public async Task<IActionResult> Index(OrderStatus? status, string? search)
        {
            var query = _db.Orders
                .Include(o => o.User)
                .Include(o => o.Items)
                .AsQueryable();

            if (status.HasValue)
                query = query.Where(o => o.Status == status.Value);

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim().TrimStart('#');
                if (int.TryParse(term, out var orderId))
                    query = query.Where(o => o.Id == orderId);
                else
                    query = query.Where(o => o.User!.Email!.Contains(term));
            }

            ViewBag.Status = status;
            ViewBag.Search = search;

            var orders = await query.OrderByDescending(o => o.CreatedAt).ToListAsync();
            return View(orders);
        }

        // GET: /AdminOrders/Details/5
        public async Task<IActionResult> Details(int id)
        {
            var order = await _db.Orders
                .Include(o => o.User)
                .Include(o => o.Items)
                .FirstOrDefaultAsync(o => o.Id == id);

            if (order == null)
                return NotFound();

            return View(order);
        }

        // POST: /AdminOrders/UpdateStatus/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateStatus(int id, OrderStatus status)
        {
            if (!ModelState.IsValid || !Enum.IsDefined(status))
            {
                TempData["Error"] = "Invalid order status.";
                return RedirectToAction(nameof(Details), new { id });
            }

            var order = await _db.Orders.FindAsync(id);
            if (order == null)
                return NotFound();

            if (order.Status == status)
            {
                TempData["Error"] = $"Order #{id} is already {status}.";
            }
            else
            {
                var oldStatus = order.Status;
                order.Status = status;
                await _db.SaveChangesAsync();
                TempData["Success"] = $"Order #{id} status changed from {oldStatus} to {status}.";
            }

            return RedirectToAction(nameof(Details), new { id });
        }
    }
}
