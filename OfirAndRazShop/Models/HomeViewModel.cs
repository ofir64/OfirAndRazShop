namespace OfirAndRazShop.Models
{
    public class CategorySummary
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public int ProductCount { get; set; }
    }

    public class HomeViewModel
    {
        public int ProductCount { get; set; }
        public List<CategorySummary> Categories { get; set; } = new();
        public List<Product> OnSale { get; set; } = new();
        public List<Product> BestSellers { get; set; } = new();
    }
}