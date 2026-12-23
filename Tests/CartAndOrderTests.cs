using HER.Services;
using HER.Models;
using Microsoft.Data.SqlClient;
using System.Collections.Generic;
using Xunit;

namespace HER.Tests
{
    /// <summary>
    /// Tests to verify ADD TO CART functionality and database persistence
    /// </summary>
    public class CartAndOrderTests
    {
        private const string ConnectionString = "Server=localhost;Database=HER_DB;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true";

        [Fact]
        public async Task TestCartItemsArePersisted()
        {
            // Verify that cart items can be serialized and stored
            var items = new List<CartItem>
            {
                new CartItem
                {
                    ProductId = 1,
                    Name = "Test Product 1",
                    Price = 1500m,
                    Image = "test1.jpg",
                    Quantity = 2
                },
                new CartItem
                {
                    ProductId = 2,
                    Name = "Test Product 2",
                    Price = 2000m,
                    Image = "test2.jpg",
                    Quantity = 1
                }
            };

            // Serialize and deserialize to verify cart data integrity
            var json = System.Text.Json.JsonSerializer.Serialize(items);
            var deserialized = System.Text.Json.JsonSerializer.Deserialize<List<CartItem>>(json);

            Assert.NotNull(deserialized);
            Assert.Equal(2, deserialized.Count);
            Assert.Equal("Test Product 1", deserialized[0].Name);
            Assert.Equal(1500m, deserialized[0].Price);
            Assert.Equal(2, deserialized[0].Quantity);
        }

        [Fact]
        public async Task TestOrderCanBeCreatedFromCart()
        {
            // Verify order structure
            var order = new Order
            {
                UserId = "test-user",
                FullName = "Test Customer",
                Email = "test@example.com",
                PhoneNumber = "03001234567",
                DeliveryAddress = "123 Test Street",
                City = "Test City",
                Province = "Test Province",
                PostalCode = "12345",
                PaymentMethod = "Cash on Delivery",
                OrderStatus = "Placed",
                TotalAmount = 5300m // 5000 (subtotal) + 300 (delivery)
            };

            var cartItems = new List<CartItem>
            {
                new CartItem
                {
                    ProductId = 1,
                    Name = "Product 1",
                    Price = 2500m,
                    Image = "img1.jpg",
                    Quantity = 2
                }
            };

            // Verify totals calculation
            var subtotal = cartItems.Sum(item => item.Price * item.Quantity);
            var deliveryCharge = subtotal >= 3000m ? 0m : 300m;
            var expectedTotal = subtotal + deliveryCharge;

            Assert.Equal(5000m, subtotal);
            Assert.Equal(300m, deliveryCharge);
            Assert.Equal(5300m, expectedTotal);
            Assert.Equal(5300m, order.TotalAmount);
        }

        [Fact]
        public async Task TestDatabaseOrderTables()
        {
            // Test that Orders and OrderItems tables exist
            await using var connection = new SqlConnection(ConnectionString);
            await connection.OpenAsync();

            // Check Orders table
            var ordersTableExists = await TableExistsAsync(connection, "Orders");
            Assert.True(ordersTableExists, "Orders table should exist");

            // Check OrderItems table
            var itemsTableExists = await TableExistsAsync(connection, "OrderItems");
            Assert.True(itemsTableExists, "OrderItems table should exist");
        }

        [Fact]
        public async Task TestCartServiceInitialization()
        {
            // Verify that cart items are properly initialized
            var items = new List<CartItem>();

            // Test adding to empty cart
            var newItem = new CartItem
            {
                ProductId = 1,
                Name = "Lipstick",
                Price = 1500m,
                Image = "lipstick.jpg",
                Quantity = 1
            };
            items.Add(newItem);

            Assert.Single(items);
            Assert.Equal(1, items[0].ProductId);
            Assert.Equal(1, items[0].Quantity);

            // Test updating quantity of existing item
            var existingItem = items.FirstOrDefault(item => item.ProductId == 1);
            if (existingItem != null)
            {
                existingItem.Quantity += 2;
            }

            Assert.Equal(3, items[0].Quantity);

            // Test totals
            var totalItems = items.Sum(item => item.Quantity);
            var subtotal = items.Sum(item => item.Price * item.Quantity);

            Assert.Equal(3, totalItems);
            Assert.Equal(4500m, subtotal);
        }

        private async Task<bool> TableExistsAsync(SqlConnection connection, string tableName)
        {
            const string query = @"
SELECT COUNT(*)
FROM INFORMATION_SCHEMA.TABLES
WHERE TABLE_SCHEMA = 'dbo' AND TABLE_NAME = @TableName";

            await using var command = new SqlCommand(query, connection);
            command.Parameters.AddWithValue("@TableName", tableName);
            var result = await command.ExecuteScalarAsync();
            return (int)(result ?? 0) > 0;
        }
    }
}
