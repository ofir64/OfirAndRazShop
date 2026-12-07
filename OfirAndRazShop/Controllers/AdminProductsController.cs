using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using OfirAndRazShop.Data;
using OfirAndRazShop.Models;

namespace OfirAndRazShop.Controllers
{
    // Only Admins can reach ANY action in this controller (checked on the server)
    [Authorize(Roles = DbSeeder.AdminRole)]
    public class AdminProductsController : Controller
    {
        private static readonly string[] AllowedImageExtensions = { ".jpg", ".jpeg", ".png", ".webp" };
        private const long MaxImageBytes = 2 * 1024 * 1024; // 2 MB

        private readonly ApplicationDbContext _db;
        private readonly IWebHostEnvironment _env;

        public AdminProductsController(ApplicationDbContext db, IWebHostEnvironment env)
        {
            _db = db;
            _env = env;
        }

        // GET: /AdminProducts
        public async Task<IActionResult> Index(string? search)
        {
            var query = _db.Products.Include(p => p.Category).Where(p => !p.IsDeleted);

            if (!string.IsNullOrWhiteSpace(search))
                query = query.Where(p => p.Name.Contains(search.Trim()));

            ViewBag.Search = search;
            var products = await query.OrderBy(p => p.Category!.Name).ThenBy(p => p.Name).ToListAsync();
            return View(products);
        }

        // GET: /AdminProducts/Create
        public async Task<IActionResult> Create()
        {
            await LoadCategoriesAsync();
            return View(new Product());
        }

        // POST: /AdminProducts/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            [Bind("Name,Description,ImageUrl,CategoryId,Price,StockQuantity,Specifications,DiscountPrice,DiscountStart,DiscountEnd,IsHidden")] Product product,
            IFormFile? imageFile)
        {
            await ValidateCategoryAsync(product.CategoryId);
            ValidateImage(imageFile);

            if (!ModelState.IsValid)
            {
                await LoadCategoriesAsync();
                return View(product);
            }

            var uploaded = await SaveImageAsync(imageFile);
            if (uploaded != null)
                product.ImageUrl = uploaded;

            product.CreatedAt = DateTime.Now;
            _db.Products.Add(product);
            await _db.SaveChangesAsync();

            TempData["Success"] = $"Product \"{product.Name}\" was added.";
            return RedirectToAction(nameof(Index));
        }

        // GET: /AdminProducts/Edit/5
        public async Task<IActionResult> Edit(int id)
        {
            var product = await _db.Products.FirstOrDefaultAsync(p => p.Id == id && !p.IsDeleted);
            if (product == null)
                return NotFound();

            await LoadCategoriesAsync();
            return View(product);
        }

        // POST: /AdminProducts/Edit/5
        // Stock is NOT edited here - only through Restock (atomic), so a purchase
        // happening at the same time can never be overwritten.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id,
            [Bind("Name,Description,ImageUrl,CategoryId,Price,Specifications,DiscountPrice,DiscountStart,DiscountEnd,IsHidden")] Product form,
            IFormFile? imageFile)
        {
            var product = await _db.Products.FirstOrDefaultAsync(p => p.Id == id && !p.IsDeleted);
            if (product == null)
                return NotFound();

            await ValidateCategoryAsync(form.CategoryId);
            ValidateImage(imageFile);

            if (!ModelState.IsValid)
            {
                form.Id = id;
                form.StockQuantity = product.StockQuantity;
                await LoadCategoriesAsync();
                return View(form);
            }

            product.Name = form.Name;
            product.Description = form.Description;
            product.CategoryId = form.CategoryId;
            product.Price = form.Price;
            product.Specifications = form.Specifications;
            product.DiscountPrice = form.DiscountPrice;
            product.DiscountStart = form.DiscountStart;
            product.DiscountEnd = form.DiscountEnd;
            product.IsHidden = form.IsHidden;
            product.ImageUrl = await SaveImageAsync(imageFile) ?? form.ImageUrl;

            await _db.SaveChangesAsync();

            TempData["Success"] = $"Product \"{product.Name}\" was updated.";
            return RedirectToAction(nameof(Index));
        }

        // POST: /AdminProducts/Restock/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Restock(int id, int amount)
        {
            if (amount <= 0 || amount > 10000)
            {
                TempData["Error"] = "Restock amount must be a whole number between 1 and 10,000.";
                return RedirectToAction(nameof(Index));
            }

            // Atomic: UPDATE Products SET StockQuantity = StockQuantity + @amount WHERE Id = @id
            var updated = await _db.Products
                .Where(p => p.Id == id && !p.IsDeleted)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.StockQuantity, p => p.StockQuantity + amount));

            if (updated == 0)
                return NotFound();

            TempData["Success"] = $"Added {amount} units to stock.";
            return RedirectToAction(nameof(Index));
        }

        // POST: /AdminProducts/ToggleHidden/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleHidden(int id)
        {
            var product = await _db.Products.FirstOrDefaultAsync(p => p.Id == id && !p.IsDeleted);
            if (product == null)
                return NotFound();

            product.IsHidden = !product.IsHidden;
            await _db.SaveChangesAsync();

            TempData["Success"] = product.IsHidden
                ? $"\"{product.Name}\" is now hidden from the catalog and the AI assistant."
                : $"\"{product.Name}\" is visible again.";
            return RedirectToAction(nameof(Index));
        }

        // POST: /AdminProducts/RemoveDiscount/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RemoveDiscount(int id)
        {
            var product = await _db.Products.FirstOrDefaultAsync(p => p.Id == id && !p.IsDeleted);
            if (product == null)
                return NotFound();

            product.DiscountPrice = null;
            product.DiscountStart = null;
            product.DiscountEnd = null;
            await _db.SaveChangesAsync();

            TempData["Success"] = $"Discount removed from \"{product.Name}\".";
            return RedirectToAction(nameof(Index));
        }

        // POST: /AdminProducts/Delete/5
        // Soft delete - the row stays in the DB so old orders remain valid
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var product = await _db.Products.FirstOrDefaultAsync(p => p.Id == id && !p.IsDeleted);
            if (product == null)
                return NotFound();

            product.IsDeleted = true;
            await _db.SaveChangesAsync();

            // Remove it from every customer's cart
            await _db.CartItems.Where(c => c.ProductId == id).ExecuteDeleteAsync();

            TempData["Success"] = $"\"{product.Name}\" was removed from the shop. Previous orders are kept.";
            return RedirectToAction(nameof(Index));
        }

        // ---------- Helpers ----------

        private async Task LoadCategoriesAsync()
        {
            var categories = await _db.Categories.OrderBy(c => c.Name).ToListAsync();
            ViewBag.Categories = new SelectList(categories, "Id", "Name");
        }

        private async Task ValidateCategoryAsync(int categoryId)
        {
            if (categoryId > 0 && !await _db.Categories.AnyAsync(c => c.Id == categoryId))
                ModelState.AddModelError(nameof(Product.CategoryId), "The selected category does not exist.");
        }

        private void ValidateImage(IFormFile? file)
        {
            if (file == null || file.Length == 0)
                return;

            var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (!AllowedImageExtensions.Contains(ext))
                ModelState.AddModelError("imageFile", "Only JPG, PNG or WEBP images are allowed.");

            if (file.Length > MaxImageBytes)
                ModelState.AddModelError("imageFile", "The image must be smaller than 2 MB.");
        }

        private async Task<string?> SaveImageAsync(IFormFile? file)
        {
            if (file == null || file.Length == 0)
                return null;

            var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
            var fileName = $"{Guid.NewGuid():N}{ext}";
            var folder = Path.Combine(_env.WebRootPath, "images", "products");
            Directory.CreateDirectory(folder);

            await using var stream = new FileStream(Path.Combine(folder, fileName), FileMode.Create);
            await file.CopyToAsync(stream);

            return "/images/products/" + fileName;
        }
    }
}
