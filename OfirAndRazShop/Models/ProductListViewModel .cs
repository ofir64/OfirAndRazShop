namespace OfirAndRazShop.Models
{
    public class ProductListViewModel
    {
        public List<Product> Products { get; set; } = new();
        public List<Category> Categories { get; set; } = new();

        // Current filter values (so the form remembers them)
        public string? Search { get; set; }
        public int? CategoryId { get; set; }
        public decimal? MinPrice { get; set; }
        public decimal? MaxPrice { get; set; }
        public bool InStockOnly { get; set; }
        public bool OnSaleOnly { get; set; }
        public string? Sort { get; set; }

        public string? ErrorMessage { get; set; }
    }
}