using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using OfirAndRazShop.Models;

namespace OfirAndRazShop.Data
{
    public static class DbSeeder
    {
        public const string AdminRole = "Admin";
        public const string CustomerRole = "Customer";

        public static async Task SeedAsync(IServiceProvider services)
        {
            using var scope = services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();

            // Applies any pending migrations automatically
            await db.Database.MigrateAsync();

            // ---------- Roles ----------
            foreach (var role in new[] { AdminRole, CustomerRole })
            {
                if (!await roleManager.RoleExistsAsync(role))
                    await roleManager.CreateAsync(new IdentityRole(role));
            }

            // ---------- Users ----------
            await EnsureUserAsync(userManager, "admin@ofirrazshop.com", "Admin123!", AdminRole);
            await EnsureUserAsync(userManager, "noa.levi@gmail.com", "Customer123!", CustomerRole);
            await EnsureUserAsync(userManager, "daniel.cohen@gmail.com", "Customer123!", CustomerRole);

            // Any existing user without a role becomes a Customer
            foreach (var user in userManager.Users.ToList())
            {
                var roles = await userManager.GetRolesAsync(user);
                if (roles.Count == 0)
                    await userManager.AddToRoleAsync(user, CustomerRole);
            }

            // ---------- Categories ----------
            if (!await db.Categories.AnyAsync())
            {
                db.Categories.AddRange(
                    new Category { Name = "Laptops", Description = "Laptops for work, study and gaming" },
                    new Category { Name = "Smartphones", Description = "Latest Android and iOS phones" },
                    new Category { Name = "Headphones", Description = "Wireless headphones and earbuds" },
                    new Category { Name = "Monitors", Description = "Monitors for office, design and gaming" },
                    new Category { Name = "Smartwatches", Description = "Smartwatches and fitness trackers" }
                );
                await db.SaveChangesAsync();
            }

            // ---------- Products ----------
            if (!await db.Products.AnyAsync())
            {
                var laptops = await db.Categories.FirstAsync(c => c.Name == "Laptops");
                var phones = await db.Categories.FirstAsync(c => c.Name == "Smartphones");
                var audio = await db.Categories.FirstAsync(c => c.Name == "Headphones");
                var monitors = await db.Categories.FirstAsync(c => c.Name == "Monitors");
                var watches = await db.Categories.FirstAsync(c => c.Name == "Smartwatches");

                Product P(string name, Category cat, decimal price, int stock, string desc,
                          string specs, string image, decimal? discount = null, bool hidden = false)
                {
                    var p = new Product
                    {
                        Name = name,
                        Category = cat,
                        Price = price,
                        StockQuantity = stock,
                        Description = desc,
                        Specifications = specs,
                        ImageUrl = "/images/products/" + image,
                        IsHidden = hidden
                    };
                    if (discount.HasValue)
                    {
                        p.DiscountPrice = discount.Value;
                        p.DiscountStart = DateTime.Now.AddDays(-1);
                        p.DiscountEnd = DateTime.Now.AddDays(5);
                    }
                    return p;
                }

                db.Products.AddRange(
                    // ===== Laptops =====
                    P("Apple MacBook Air 13\" M3", laptops, 1099m, 12,
                      "Thin and silent laptop with all-day battery life, ideal for students and professionals.",
                      "CPU: Apple M3 8-core; RAM: 16 GB; Storage: 256 GB SSD; Screen: 13.6 inch Liquid Retina; Battery: up to 18 hours; Weight: 1.24 kg; OS: macOS",
                      "macbook-air-m3.jpg"),
                    P("Dell XPS 14", laptops, 1499m, 6,
                      "Premium 14-inch laptop with a stunning OLED display and a compact aluminum body.",
                      "CPU: Intel Core Ultra 7 155H; RAM: 16 GB; Storage: 512 GB SSD; Screen: 14.5 inch OLED 3.2K; GPU: Intel Arc; Weight: 1.68 kg; OS: Windows 11",
                      "dell-xps-14.jpg"),
                    P("Lenovo IdeaPad Slim 5", laptops, 749m, 15,
                      "Great value everyday laptop with a fast Ryzen processor and plenty of memory.",
                      "CPU: AMD Ryzen 7 7730U; RAM: 16 GB; Storage: 512 GB SSD; Screen: 15.6 inch Full HD IPS; Battery: up to 11 hours; Weight: 1.79 kg; OS: Windows 11",
                      "lenovo-ideapad-slim-5.jpg"),
                    P("HP Pavilion 15", laptops, 649m, 9,
                      "Reliable budget laptop for browsing, office work and online classes.",
                      "CPU: Intel Core i5-1335U; RAM: 8 GB; Storage: 512 GB SSD; Screen: 15.6 inch Full HD; Weight: 1.75 kg; OS: Windows 11",
                      "hp-pavilion-15.jpg"),
                    P("ASUS ROG Strix G16", laptops, 1599m, 4,
                      "High-performance gaming laptop with a fast 240Hz display and RTX graphics.",
                      "CPU: Intel Core i9-14900HX; RAM: 32 GB; Storage: 1 TB SSD; GPU: NVIDIA GeForce RTX 4070 8 GB; Screen: 16 inch QHD 240Hz; Weight: 2.5 kg; OS: Windows 11",
                      "asus-rog-strix-g16.jpg"),
                    P("Acer Aspire 5", laptops, 549m, 0,
                      "Affordable 15.6-inch laptop for everyday tasks.",
                      "CPU: Intel Core i5-1235U; RAM: 8 GB; Storage: 256 GB SSD; Screen: 15.6 inch Full HD; Weight: 1.8 kg; OS: Windows 11",
                      "acer-aspire-5.jpg"),

                    // ===== Smartphones =====
                    P("Apple iPhone 16 128GB", phones, 799m, 20,
                      "Apple's latest iPhone with the A18 chip, a 48 MP camera and the new Camera Control button.",
                      "Screen: 6.1 inch OLED; Chip: Apple A18; Storage: 128 GB; Camera: 48 MP main + 12 MP ultra-wide; Battery: up to 22 hours video; 5G: Yes",
                      "iphone-16.jpg"),
                    P("Apple iPhone 16 Pro 256GB", phones, 1099m, 8,
                      "Pro iPhone with a titanium design, triple camera system and 5x telephoto zoom.",
                      "Screen: 6.3 inch OLED 120Hz; Chip: Apple A18 Pro; Storage: 256 GB; Camera: 48 MP main + 48 MP ultra-wide + 12 MP 5x telephoto; Battery: up to 27 hours video; 5G: Yes",
                      "iphone-16-pro.jpg"),
                    P("Samsung Galaxy S25", phones, 799m, 14,
                      "Compact Android flagship with Galaxy AI features and a bright 120Hz display.",
                      "Screen: 6.2 inch Dynamic AMOLED 120Hz; Processor: Snapdragon 8 Elite; RAM: 12 GB; Storage: 256 GB; Camera: 50 MP main + 12 MP ultra-wide + 10 MP telephoto; Battery: 4000 mAh; 5G: Yes",
                      "galaxy-s25.jpg"),
                    P("Samsung Galaxy A55", phones, 449m, 25,
                      "Mid-range phone with a premium look, water resistance and long battery life.",
                      "Screen: 6.6 inch Super AMOLED 120Hz; Processor: Exynos 1480; RAM: 8 GB; Storage: 128 GB; Camera: 50 MP main; Battery: 5000 mAh; Water resistance: IP67; 5G: Yes",
                      "galaxy-a55.jpg", discount: 399m),
                    P("Google Pixel 9", phones, 799m, 10,
                      "Google's phone with a clean Android experience and an excellent camera.",
                      "Screen: 6.3 inch OLED 120Hz; Processor: Google Tensor G4; RAM: 12 GB; Storage: 128 GB; Camera: 50 MP main + 48 MP ultra-wide; Battery: 4700 mAh; 5G: Yes",
                      "pixel-9.jpg"),
                    P("Xiaomi Redmi Note 13 Pro", phones, 329m, 18,
                      "Budget-friendly phone with a 200 MP camera and fast charging.",
                      "Screen: 6.67 inch AMOLED 120Hz; Processor: Snapdragon 7s Gen 2; RAM: 8 GB; Storage: 256 GB; Camera: 200 MP main; Battery: 5100 mAh; Charging: 67W",
                      "redmi-note-13-pro.jpg"),

                    // ===== Headphones =====
                    P("Sony WH-1000XM5", audio, 399m, 11,
                      "Industry-leading noise cancelling headphones with exceptional sound and comfort.",
                      "Type: Over-ear wireless; Noise cancelling: Active (ANC); Battery: up to 30 hours; Bluetooth: 5.2; Weight: 250 g; Multipoint: Yes",
                      "sony-wh-1000xm5.jpg", discount: 329m),
                    P("Apple AirPods Pro 2", audio, 249m, 30,
                      "Wireless earbuds with active noise cancellation and seamless iPhone integration.",
                      "Type: In-ear wireless; Noise cancelling: Active (ANC); Battery: up to 6 hours (30 with case); Charging case: USB-C; Water resistance: IP54",
                      "airpods-pro-2.jpg"),
                    P("Bose QuietComfort Ultra Headphones", audio, 429m, 5,
                      "Premium over-ear headphones with immersive spatial audio and powerful noise cancelling.",
                      "Type: Over-ear wireless; Noise cancelling: Active (ANC); Battery: up to 24 hours; Bluetooth: 5.3; Weight: 254 g",
                      "bose-qc-ultra.jpg"),
                    P("JBL Tune 520BT", audio, 49m, 40,
                      "Lightweight and affordable wireless headphones with JBL Pure Bass sound.",
                      "Type: On-ear wireless; Noise cancelling: No; Battery: up to 57 hours; Bluetooth: 5.3; Weight: 157 g",
                      "jbl-tune-520bt.jpg"),
                    P("Samsung Galaxy Buds3 Pro", audio, 249m, 7,
                      "Premium Samsung earbuds with adaptive noise cancelling.",
                      "Type: In-ear wireless; Noise cancelling: Active (ANC); Battery: up to 6 hours (26 with case); Water resistance: IP57",
                      "galaxy-buds3-pro.jpg", hidden: true),

                    // ===== Monitors =====
                    P("Dell UltraSharp U2723QE 27\" 4K", monitors, 579m, 7,
                      "Professional 4K monitor with excellent color accuracy and a USB-C hub.",
                      "Size: 27 inch; Resolution: 3840x2160 (4K); Panel: IPS Black; Refresh rate: 60Hz; Ports: USB-C 90W, HDMI, DisplayPort",
                      "dell-u2723qe.jpg"),
                    P("LG UltraGear 27\" OLED Gaming Monitor", monitors, 899m, 3,
                      "Ultra-fast OLED gaming monitor with perfect blacks and 240Hz refresh rate.",
                      "Size: 27 inch; Resolution: 2560x1440 (QHD); Panel: OLED; Refresh rate: 240Hz; Response time: 0.03 ms; Ports: HDMI 2.1, DisplayPort",
                      "lg-ultragear-oled.jpg"),
                    P("Samsung Odyssey G5 32\"", monitors, 299m, 13,
                      "Curved QHD gaming monitor that offers great value for gamers.",
                      "Size: 32 inch curved; Resolution: 2560x1440 (QHD); Panel: VA; Refresh rate: 165Hz; Response time: 1 ms",
                      "samsung-odyssey-g5.jpg", discount: 249m),
                    P("ASUS ProArt PA278CV", monitors, 449m, 6,
                      "Color-accurate monitor for designers and photo editors.",
                      "Size: 27 inch; Resolution: 2560x1440 (QHD); Panel: IPS; Refresh rate: 75Hz; Color: 100% sRGB; Ports: USB-C 65W, HDMI, DisplayPort",
                      "asus-proart-pa278cv.jpg"),
                    P("AOC 24G2SP 24\"", monitors, 179m, 20,
                      "Budget gaming monitor with a fast 165Hz IPS panel.",
                      "Size: 24 inch; Resolution: 1920x1080 (Full HD); Panel: IPS; Refresh rate: 165Hz; Response time: 1 ms",
                      "aoc-24g2sp.jpg"),

                    // ===== Smartwatches =====
                    P("Apple Watch Series 10", watches, 399m, 15,
                      "Apple's thinnest watch with a larger display and advanced health features.",
                      "Case size: 42 mm; Display: OLED Always-On; Battery: up to 18 hours; GPS: Yes; Water resistance: 50 m; Compatible with: iPhone",
                      "apple-watch-series-10.jpg"),
                    P("Samsung Galaxy Watch7", watches, 299m, 12,
                      "Android smartwatch with advanced sleep tracking and health insights.",
                      "Case size: 44 mm; Display: Super AMOLED; Battery: up to 40 hours; GPS: Yes; Water resistance: 5ATM; Compatible with: Android",
                      "galaxy-watch7.jpg", discount: 249m),
                    P("Garmin Forerunner 265", watches, 449m, 8,
                      "Running smartwatch with an AMOLED display and detailed training metrics.",
                      "Case size: 46 mm; Display: AMOLED; Battery: up to 13 days; GPS: Multi-band; Water resistance: 5ATM; Compatible with: iPhone and Android",
                      "garmin-forerunner-265.jpg"),
                    P("Google Pixel Watch 3", watches, 349m, 9,
                      "Elegant round smartwatch with Fitbit health tracking built in.",
                      "Case size: 41 mm; Display: AMOLED; Battery: up to 24 hours; GPS: Yes; Water resistance: 5ATM; Compatible with: Android",
                      "pixel-watch-3.jpg"),
                    P("Fitbit Charge 6", watches, 159m, 22,
                      "Slim fitness tracker with heart rate monitoring and built-in GPS.",
                      "Display: AMOLED; Battery: up to 7 days; GPS: Yes; Water resistance: 50 m; Compatible with: iPhone and Android",
                      "fitbit-charge-6.jpg")
                );
                await db.SaveChangesAsync();
            }
        }

        private static async Task EnsureUserAsync(UserManager<IdentityUser> userManager,
            string email, string password, string role)
        {
            var user = await userManager.FindByEmailAsync(email);
            if (user == null)
            {
                user = new IdentityUser { UserName = email, Email = email, EmailConfirmed = true };
                var result = await userManager.CreateAsync(user, password);
                if (!result.Succeeded)
                    throw new Exception("Seeding user failed: " +
                        string.Join(", ", result.Errors.Select(e => e.Description)));
            }
            if (!await userManager.IsInRoleAsync(user, role))
                await userManager.AddToRoleAsync(user, role);
            // The admin must not also be a customer
            if (role == AdminRole && await userManager.IsInRoleAsync(user, CustomerRole))
                await userManager.RemoveFromRoleAsync(user, CustomerRole);
        }
    }
}
