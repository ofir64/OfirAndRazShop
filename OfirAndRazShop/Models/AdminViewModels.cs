namespace OfirAndRazShop.Models
{
    public class CustomerSummary
    {
        public string Id { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public int OrderCount { get; set; }
        public decimal TotalSpent { get; set; }
        public DateTime? LastOrder { get; set; }
    }

    public class CustomerDetailsViewModel
    {
        public string Id { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public List<Order> Orders { get; set; } = new();

        public decimal TotalSpent => Orders.Sum(o => o.TotalAmount);
    }

    public class AdminDashboardViewModel
    {
        public int VisibleProducts { get; set; }
        public int HiddenProducts { get; set; }
        public int CustomerCount { get; set; }
        public decimal TotalRevenue { get; set; }
        public Dictionary<OrderStatus, int> OrdersByStatus { get; set; } = new();
        public List<Product> LowStock { get; set; } = new();
        public List<Order> RecentOrders { get; set; } = new();

        public int TotalOrders => OrdersByStatus.Values.Sum();
    }
}
