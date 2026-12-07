using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using OfirAndRazShop.Models;

namespace OfirAndRazShop.Data
{
    public class ApplicationDbContext : IdentityDbContext
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        public DbSet<Category> Categories => Set<Category>();
        public DbSet<Product> Products => Set<Product>();
        public DbSet<CartItem> CartItems => Set<CartItem>();
        public DbSet<Order> Orders => Set<Order>();
        public DbSet<OrderItem> OrderItems => Set<OrderItem>();

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder); // required for Identity tables

            builder.Entity<Category>()
                .HasIndex(c => c.Name)
                .IsUnique();

            builder.Entity<Product>(e =>
            {
                // Database-level guarantee: stock never negative, price always positive
                e.ToTable(t =>
                {
                    t.HasCheckConstraint("CK_Product_Stock_NonNegative", "[StockQuantity] >= 0");
                    t.HasCheckConstraint("CK_Product_Price_Positive", "[Price] > 0");
                });

                e.HasOne(p => p.Category)
                 .WithMany(c => c.Products)
                 .HasForeignKey(p => p.CategoryId)
                 .OnDelete(DeleteBehavior.Restrict);
            });

            builder.Entity<CartItem>(e =>
            {
                // one row per product per user
                e.HasIndex(c => new { c.UserId, c.ProductId }).IsUnique();

                e.HasOne(c => c.Product).WithMany()
                 .HasForeignKey(c => c.ProductId)
                 .OnDelete(DeleteBehavior.Cascade);

                e.HasOne(c => c.User).WithMany()
                 .HasForeignKey(c => c.UserId)
                 .OnDelete(DeleteBehavior.Cascade);
            });

            builder.Entity<Order>(e =>
            {
                e.HasIndex(o => o.CheckoutId).IsUnique();

                e.Property(o => o.Status)
                 .HasConversion<string>()
                 .HasMaxLength(20);

                e.HasOne(o => o.User).WithMany()
                 .HasForeignKey(o => o.UserId)
                 .OnDelete(DeleteBehavior.Restrict);
            });

            builder.Entity<OrderItem>(e =>
            {
                e.HasOne(i => i.Order)
                 .WithMany(o => o.Items)
                 .HasForeignKey(i => i.OrderId)
                 .OnDelete(DeleteBehavior.Cascade);

                e.HasOne(i => i.Product).WithMany()
                 .HasForeignKey(i => i.ProductId)
                 .OnDelete(DeleteBehavior.Restrict);
            });
        }
    }
}
