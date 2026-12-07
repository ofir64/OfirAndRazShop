using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OfirAndRazShop.Data;
using OfirAndRazShop.Models;

namespace OfirAndRazShop.Controllers
{
    [Authorize(Roles = DbSeeder.AdminRole)]
    public class AdminCategoriesController : Controller
    {
        private const int MinimumCategories = 4;
        private readonly ApplicationDbContext _db;

        public AdminCategoriesController(ApplicationDbContext db)
        {
            _db = db;
        }

        // GET: /AdminCategories
        public async Task<IActionResult> Index()
        {
            var categories = await _db.Categories
                .OrderBy(c => c.Name)
                .Select(c => new CategorySummary
                {
                    Id = c.Id,
                    Name = c.Name,
                    Description = c.Description,
                    ProductCount = c.Products.Count(p => !p.IsDeleted)
                })
                .ToListAsync();

            return View(categories);
        }

        // GET: /AdminCategories/Create
        public IActionResult Create()
        {
            return View(new Category());
        }

        // POST: /AdminCategories/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("Name,Description")] Category category)
        {
            category.Name = category.Name.Trim();

            if (await _db.Categories.AnyAsync(c => c.Name == category.Name))
                ModelState.AddModelError(nameof(Category.Name), "A category with this name already exists.");

            if (!ModelState.IsValid)
                return View(category);

            _db.Categories.Add(category);
            await _db.SaveChangesAsync();

            TempData["Success"] = $"Category \"{category.Name}\" was added.";
            return RedirectToAction(nameof(Index));
        }

        // GET: /AdminCategories/Edit/5
        public async Task<IActionResult> Edit(int id)
        {
            var category = await _db.Categories.FindAsync(id);
            if (category == null)
                return NotFound();

            return View(category);
        }

        // POST: /AdminCategories/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, [Bind("Name,Description")] Category form)
        {
            var category = await _db.Categories.FindAsync(id);
            if (category == null)
                return NotFound();

            form.Name = form.Name.Trim();

            if (await _db.Categories.AnyAsync(c => c.Name == form.Name && c.Id != id))
                ModelState.AddModelError(nameof(Category.Name), "A category with this name already exists.");

            if (!ModelState.IsValid)
            {
                form.Id = id;
                return View(form);
            }

            category.Name = form.Name;
            category.Description = form.Description;
            await _db.SaveChangesAsync();

            TempData["Success"] = $"Category \"{category.Name}\" was updated.";
            return RedirectToAction(nameof(Index));
        }

        // POST: /AdminCategories/Delete/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var category = await _db.Categories.FindAsync(id);
            if (category == null)
                return NotFound();

            if (await _db.Categories.CountAsync() <= MinimumCategories)
            {
                TempData["Error"] = $"The shop must have at least {MinimumCategories} categories.";
            }
            else if (await _db.Products.AnyAsync(p => p.CategoryId == id))
            {
                TempData["Error"] = $"Cannot delete \"{category.Name}\" because it contains products (including removed products kept for old orders).";
            }
            else
            {
                _db.Categories.Remove(category);
                await _db.SaveChangesAsync();
                TempData["Success"] = $"Category \"{category.Name}\" was deleted.";
            }

            return RedirectToAction(nameof(Index));
        }
    }
}