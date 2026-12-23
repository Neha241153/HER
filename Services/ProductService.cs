using HER.Models;
using Microsoft.Data.SqlClient;

namespace HER.Services
{
    public class ProductService
    {
        private readonly string _connectionString;

        public ProductService(IConfiguration configuration)
        {
            _connectionString =
                configuration.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException(
                    "DefaultConnection was not found.");
        }

        public async Task<List<Product>> GetProductsAsync()
        {
            var products = new List<Product>();

            var productLookup = new Dictionary<int, Product>();

            const string productQuery = @"
                SELECT
                    ProductID,
                    Name,
                    Description,
                    Price,
                    Category,
                    ImageURL,
                    StockQuantity
                FROM dbo.Products
                ORDER BY ProductID;";

            const string shadeQuery = @"
    SELECT
        ShadeID,
        ProductID,
        ShadeName,
        HexColor,
        ImageURL,
        IsActive
    FROM dbo.ProductShades
    WHERE IsActive = 1
    ORDER BY ProductID, ShadeID;";

            await using var connection =
                new SqlConnection(_connectionString);

            await connection.OpenAsync();

            await using (var command =
                new SqlCommand(productQuery, connection))
            await using (var reader = await command.ExecuteReaderAsync())
            {
                while (await reader.ReadAsync())
                {
                    var product = new Product
                    {
                        Id = reader.GetInt32(reader.GetOrdinal("ProductID")),

                        Name = reader.GetString(reader.GetOrdinal("Name")),

                        Description = reader.IsDBNull(
                            reader.GetOrdinal("Description"))
                            ? ""
                            : reader.GetString(reader.GetOrdinal("Description")),

                        Price = reader.GetDecimal(reader.GetOrdinal("Price")),

                        Category = reader.IsDBNull(
                            reader.GetOrdinal("Category"))
                            ? ""
                            : reader.GetString(reader.GetOrdinal("Category")),

                        Image = reader.IsDBNull(
                            reader.GetOrdinal("ImageURL"))
                            ? ""
                            : reader.GetString(reader.GetOrdinal("ImageURL")),

                        StockQuantity = reader.IsDBNull(
                            reader.GetOrdinal("StockQuantity"))
                            ? 0
                            : reader.GetInt32(reader.GetOrdinal("StockQuantity"))
                    };

                    products.Add(product);
                    productLookup[product.Id] = product;
                }
            }

            await using (var command =
                new SqlCommand(shadeQuery, connection))
            await using (var reader = await command.ExecuteReaderAsync())
            {
                while (await reader.ReadAsync())
                {
                    int productId =
                        reader.GetInt32(reader.GetOrdinal("ProductID"));

                    if (!productLookup.TryGetValue(productId, out var product))
                        continue;

                    product.Shades.Add(new ProductShade
                    {
                        ShadeID = reader.GetInt32(
        reader.GetOrdinal("ShadeID")),

                        ProductID = productId,

                        ShadeName = reader.GetString(
        reader.GetOrdinal("ShadeName")),

                        HexColor = reader.IsDBNull(
        reader.GetOrdinal("HexColor"))
        ? null
        : reader.GetString(reader.GetOrdinal("HexColor")),

                        ImageURL = reader.IsDBNull(
        reader.GetOrdinal("ImageURL"))
        ? ""
        : reader.GetString(reader.GetOrdinal("ImageURL")),

                        IsActive = reader.GetBoolean(
        reader.GetOrdinal("IsActive"))
                    });
                }
            }

            return products;
        }
    }
}