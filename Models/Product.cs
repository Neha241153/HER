namespace HER.Models
{
    public class Product
    {
        public int Id { get; set; }

        public string Name { get; set; } = "";

        public string Description { get; set; } = "";

        public string Category { get; set; } = "";

        public decimal Price { get; set; }

        public string Image { get; set; } = "";

        public string Badge { get; set; } = "";

        public int StockQuantity { get; set; }

        public List<ProductShade> Shades { get; set; } = new();
    }

    public class ProductShade
    {
        public int ShadeID { get; set; }

        public int ProductID { get; set; }

        public string ShadeName { get; set; } = "";

        public string? HexColor { get; set; }

        public string? ImageURL { get; set; }

        public bool IsActive { get; set; } = true;
    }
}