
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using HER.Models;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;

namespace HER.Services
{
    public class OrderService
    {
        private readonly string _connectionString;

        public OrderService(IConfiguration configuration)
        {
            _connectionString =
                configuration.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException(
                    "DefaultConnection was not found.");
        }

        public async Task EnsureSchemaAsync()
        {
            const string sql = @"
IF COL_LENGTH('dbo.Orders', 'CouponCode') IS NULL
BEGIN
    ALTER TABLE dbo.Orders
    ADD CouponCode NVARCHAR(40) NOT NULL
        CONSTRAINT DF_Orders_CouponCode DEFAULT('');
END;

IF COL_LENGTH('dbo.Orders', 'DiscountAmount') IS NULL
BEGIN
    ALTER TABLE dbo.Orders
    ADD DiscountAmount DECIMAL(18,2) NOT NULL
        CONSTRAINT DF_Orders_DiscountAmount DEFAULT(0);
END;

IF COL_LENGTH('dbo.Orders', 'DeliveryCharge') IS NULL
BEGIN
    ALTER TABLE dbo.Orders
    ADD DeliveryCharge DECIMAL(18,2) NOT NULL
        CONSTRAINT DF_Orders_DeliveryCharge DEFAULT(0);
END;

IF COL_LENGTH('dbo.Orders', 'CustomerReceived') IS NULL
BEGIN
    ALTER TABLE dbo.Orders
    ADD CustomerReceived BIT NOT NULL
        CONSTRAINT DF_Orders_CustomerReceived DEFAULT(0);
END;

IF COL_LENGTH('dbo.Orders', 'CustomerReceivedAt') IS NULL
BEGIN
    ALTER TABLE dbo.Orders
    ADD CustomerReceivedAt DATETIME2 NULL;
END;

IF COL_LENGTH('dbo.OrderItems', 'ShadeName') IS NULL
BEGIN
    ALTER TABLE dbo.OrderItems
    ADD ShadeName NVARCHAR(100) NULL;
END;

IF OBJECT_ID('dbo.Coupons', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Coupons
    (
        CouponId INT IDENTITY(1,1) PRIMARY KEY,
        Code NVARCHAR(40) NOT NULL UNIQUE,
        DiscountType NVARCHAR(20) NOT NULL,
        DiscountValue DECIMAL(18,2) NOT NULL,
        MinimumOrderAmount DECIMAL(18,2) NOT NULL DEFAULT(0),
        ExpiryDate DATETIME2 NULL,
        IsActive BIT NOT NULL DEFAULT(1)
    );
END;
";

            await using var connection =
                new SqlConnection(_connectionString);

            await connection.OpenAsync();

            await using var command =
                new SqlCommand(sql, connection);

            await command.ExecuteNonQueryAsync();
        }

        public async Task<int> CreateOrderAsync(
            Order order,
            IReadOnlyCollection<CartItem> items,
            string couponCode = "",
            decimal deliveryCharge = 0m)
        {
            if (items == null || items.Count == 0)
                throw new InvalidOperationException("Your cart is empty.");

            if (order.PaymentMethod != "Cash on Delivery")
                throw new InvalidOperationException(
                    "The selected payment method is not supported.");

            if (deliveryCharge < 0)
                throw new InvalidOperationException(
                    "Delivery charge cannot be negative.");

            await EnsureSchemaAsync();

            await using var connection =
                new SqlConnection(_connectionString);

            await connection.OpenAsync();

            await using var transaction =
                (SqlTransaction)await connection.BeginTransactionAsync();

            try
            {
                var verifiedPrices = new Dictionary<int, decimal>();

                // Combine quantities of the same product,
                // even when the customer selected different shades.
                var groupedItems = items
                    .GroupBy(x => x.ProductId)
                    .ToDictionary(
                        group => group.Key,
                        group => group.Sum(x => x.Quantity));

                foreach (var item in items)
                {
                    if (item.ProductId <= 0 || item.Quantity <= 0)
                        throw new InvalidOperationException(
                            "A cart item is invalid.");
                }

                // Verify product availability and stock.
                foreach (var group in groupedItems)
                {
                    const string productSql = @"
SELECT Price
FROM dbo.Products WITH (UPDLOCK, HOLDLOCK)
WHERE ProductID = @ProductId
AND StockQuantity >= @Quantity
AND IsActive = 1;";

                    await using var productCommand =
                        new SqlCommand(
                            productSql, connection, transaction);

                    productCommand.Parameters.AddWithValue(
                        "@ProductId", group.Key);

                    productCommand.Parameters.AddWithValue(
                        "@Quantity", group.Value);

                    var result =
                        await productCommand.ExecuteScalarAsync();

                    if (result == null || result == DBNull.Value)
                    {
                        var productName = items
                            .First(x => x.ProductId == group.Key).Name;

                        throw new InvalidOperationException(
                            $"{productName} is unavailable or has insufficient stock.");
                    }

                    verifiedPrices[group.Key] =
                        Convert.ToDecimal(result);
                }

                // Validate selected shades.
                foreach (var item in items)
                {
                    string shadeName = (item.ShadeName ?? "").Trim();

                    if (string.IsNullOrWhiteSpace(shadeName))
                        continue;

                    const string shadeSql = @"
SELECT COUNT(1)
FROM dbo.ProductShades
WHERE ProductID = @ProductId
AND ShadeName = @ShadeName
AND IsActive = 1;";

                    await using var shadeCommand =
                        new SqlCommand(
                            shadeSql, connection, transaction);

                    shadeCommand.Parameters.AddWithValue(
                        "@ProductId", item.ProductId);

                    shadeCommand.Parameters.AddWithValue(
                        "@ShadeName", shadeName);

                    int shadeExists = Convert.ToInt32(
                        await shadeCommand.ExecuteScalarAsync());

                    if (shadeExists == 0)
                    {
                        throw new InvalidOperationException(
                            $"The selected shade '{shadeName}' is unavailable for {item.Name}.");
                    }
                }

                decimal subtotal = items.Sum(
                    item => verifiedPrices[item.ProductId] * item.Quantity);

                decimal discount = 0m;

                string normalizedCoupon =
                    (couponCode ?? "").Trim().ToUpperInvariant();

                // Validate coupon.
                if (!string.IsNullOrWhiteSpace(normalizedCoupon))
                {
                    const string couponSql = @"
SELECT DiscountType, DiscountValue, MinimumOrderAmount
FROM dbo.Coupons
WHERE Code = @Code
AND IsActive = 1
AND (ExpiryDate IS NULL OR ExpiryDate > SYSUTCDATETIME());";

                    await using var couponCommand =
                        new SqlCommand(
                            couponSql, connection, transaction);

                    couponCommand.Parameters.AddWithValue(
                        "@Code", normalizedCoupon);

                    await using var reader =
                        await couponCommand.ExecuteReaderAsync();

                    if (!await reader.ReadAsync())
                    {
                        throw new InvalidOperationException(
                            "Invalid, expired or inactive coupon.");
                    }

                    string discountType = reader.GetString(0);
                    decimal discountValue = reader.GetDecimal(1);
                    decimal minimumAmount = reader.GetDecimal(2);

                    await reader.CloseAsync();

                    if (subtotal < minimumAmount)
                    {
                        throw new InvalidOperationException(
                            $"Minimum order amount for this coupon is {minimumAmount:N2}.");
                    }

                    if (discountType.Equals(
                        "Percentage",
                        StringComparison.OrdinalIgnoreCase))
                    {
                        if (discountValue <= 0 || discountValue > 100)
                            throw new InvalidOperationException(
                                "Invalid percentage discount.");

                        discount = subtotal * discountValue / 100m;
                    }
                    else if (discountType.Equals(
                        "Fixed",
                        StringComparison.OrdinalIgnoreCase))
                    {
                        if (discountValue <= 0)
                            throw new InvalidOperationException(
                                "Invalid fixed discount.");

                        discount = discountValue;
                    }
                    else
                    {
                        throw new InvalidOperationException(
                            "Invalid coupon discount type.");
                    }

                    discount = Math.Min(discount, subtotal);
                }

                decimal total =
                    subtotal + deliveryCharge - discount;

                // Create order.
                const string orderSql = @"
INSERT INTO dbo.Orders
(
    UserId, FullName, Email, PhoneNumber,
    DeliveryAddress, City, Province, PostalCode,
    OrderDate, TotalAmount, DeliveryCharge,
    PaymentMethod, OrderStatus, CouponCode,
    DiscountAmount, CustomerReceived, CustomerReceivedAt
)
OUTPUT INSERTED.OrderId
VALUES
(
    @UserId, @FullName, @Email, @PhoneNumber,
    @DeliveryAddress, @City, @Province, @PostalCode,
    SYSUTCDATETIME(), @TotalAmount, @DeliveryCharge,
    @PaymentMethod, 'Placed', @CouponCode,
    @DiscountAmount, 0, NULL
);";

                await using var orderCommand =
                    new SqlCommand(
                        orderSql, connection, transaction);

                orderCommand.Parameters.AddWithValue(
                    "@UserId",
                    string.IsNullOrWhiteSpace(order.UserId)
                        ? DBNull.Value
                        : order.UserId);

                orderCommand.Parameters.AddWithValue(
                    "@FullName", order.FullName);

                orderCommand.Parameters.AddWithValue(
                    "@Email", order.Email);

                orderCommand.Parameters.AddWithValue(
                    "@PhoneNumber", order.PhoneNumber);

                orderCommand.Parameters.AddWithValue(
                    "@DeliveryAddress", order.DeliveryAddress);

                orderCommand.Parameters.AddWithValue(
                    "@City", order.City);

                orderCommand.Parameters.AddWithValue(
                    "@Province", order.Province);

                orderCommand.Parameters.AddWithValue(
                    "@PostalCode",
                    string.IsNullOrWhiteSpace(order.PostalCode)
                        ? DBNull.Value
                        : order.PostalCode);

                orderCommand.Parameters.AddWithValue(
                    "@TotalAmount", total);

                orderCommand.Parameters.AddWithValue(
                    "@DeliveryCharge", deliveryCharge);

                orderCommand.Parameters.AddWithValue(
                    "@PaymentMethod", order.PaymentMethod);

                orderCommand.Parameters.AddWithValue(
                    "@CouponCode", normalizedCoupon);

                orderCommand.Parameters.AddWithValue(
                    "@DiscountAmount", discount);

                int orderId = Convert.ToInt32(
                    await orderCommand.ExecuteScalarAsync());

                // Save each cart line separately so different shades
                // of the same product remain separate order items.
                foreach (var item in items)
                {
                    decimal price = verifiedPrices[item.ProductId];

                    const string itemSql = @"
INSERT INTO dbo.OrderItems
(
    OrderId, ProductId, Quantity, UnitPrice, ShadeName
)
VALUES
(
    @OrderId, @ProductId, @Quantity, @UnitPrice, @ShadeName
);";

                    await using var itemCommand =
                        new SqlCommand(
                            itemSql, connection, transaction);

                    itemCommand.Parameters.AddWithValue(
                        "@OrderId", orderId);

                    itemCommand.Parameters.AddWithValue(
                        "@ProductId", item.ProductId);

                    itemCommand.Parameters.AddWithValue(
                        "@Quantity", item.Quantity);

                    itemCommand.Parameters.AddWithValue(
                        "@UnitPrice", price);

                    itemCommand.Parameters.AddWithValue(
                        "@ShadeName",
                        string.IsNullOrWhiteSpace(item.ShadeName)
                            ? DBNull.Value
                            : item.ShadeName.Trim());

                    await itemCommand.ExecuteNonQueryAsync();
                }

                // Deduct combined stock once per product.
                foreach (var group in groupedItems)
                {
                    const string stockSql = @"
UPDATE dbo.Products
SET StockQuantity = StockQuantity - @Quantity
WHERE ProductID = @ProductId
AND StockQuantity >= @Quantity;";

                    await using var stockCommand =
                        new SqlCommand(
                            stockSql, connection, transaction);

                    stockCommand.Parameters.AddWithValue(
                        "@ProductId", group.Key);

                    stockCommand.Parameters.AddWithValue(
                        "@Quantity", group.Value);

                    int affected =
                        await stockCommand.ExecuteNonQueryAsync();

                    if (affected != 1)
                    {
                        throw new InvalidOperationException(
                            "Product stock changed during checkout. Please try again.");
                    }
                }

                await transaction.CommitAsync();

                order.OrderId = orderId;
                order.TotalAmount = total;
                order.DeliveryCharge = deliveryCharge;
                order.DiscountAmount = discount;
                order.CouponCode = normalizedCoupon;
                order.OrderStatus = "Placed";
                order.CustomerReceived = false;
                order.CustomerReceivedAt = null;

                return orderId;
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
        }

        // Customer confirms receipt of a delivered order.
        public async Task<bool> ConfirmOrderReceivedAsync(
            string userId,
            int orderId)
        {
            if (string.IsNullOrWhiteSpace(userId) || orderId <= 0)
                return false;

            await EnsureSchemaAsync();

            await using var connection =
                new SqlConnection(_connectionString);

            await connection.OpenAsync();

            const string sql = @"
UPDATE dbo.Orders
SET CustomerReceived = 1,
    CustomerReceivedAt = SYSUTCDATETIME()
WHERE OrderId = @OrderId
AND UserId = @UserId
AND OrderStatus = 'Delivered'
AND CustomerReceived = 0;";

            await using var command =
                new SqlCommand(sql, connection);

            command.Parameters.Add(
                "@OrderId", System.Data.SqlDbType.Int).Value = orderId;

            command.Parameters.Add(
                "@UserId", System.Data.SqlDbType.NVarChar, 450).Value = userId;

            return await command.ExecuteNonQueryAsync() == 1;
        }

        // Get all orders belonging to a customer.
        public async Task<List<Order>> GetOrdersAsync(string userId)
        {
            var orders = new List<Order>();

            if (string.IsNullOrWhiteSpace(userId))
                return orders;

            await EnsureSchemaAsync();

            await using var connection =
                new SqlConnection(_connectionString);

            await connection.OpenAsync();

            const string sql = @"
SELECT OrderId, UserId, FullName, Email, PhoneNumber,
       DeliveryAddress, City, Province, PostalCode,
       OrderDate, TotalAmount, DeliveryCharge,
       PaymentMethod, OrderStatus, CouponCode,
       DiscountAmount, CustomerReceived, CustomerReceivedAt
FROM dbo.Orders
WHERE UserId = @UserId
ORDER BY OrderDate DESC, OrderId DESC;";

            await using var command =
                new SqlCommand(sql, connection);

            command.Parameters.Add(
                "@UserId", System.Data.SqlDbType.NVarChar, 450).Value = userId;

            await using var reader =
                await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                orders.Add(ReadOrder(reader));
            }

            await reader.CloseAsync();

            foreach (var order in orders)
            {
                order.Items = await GetOrderItemsAsync(
                    connection, order.OrderId);
            }

            return orders;
        }

        // Get one order belonging to the specified customer.
        public async Task<Order?> GetOrderAsync(
            string userId,
            int orderId)
        {
            if (string.IsNullOrWhiteSpace(userId))
                return null;

            await EnsureSchemaAsync();

            await using var connection =
                new SqlConnection(_connectionString);

            await connection.OpenAsync();

            const string sql = @"
SELECT OrderId, UserId, FullName, Email, PhoneNumber,
       DeliveryAddress, City, Province, PostalCode,
       OrderDate, TotalAmount, DeliveryCharge,
       PaymentMethod, OrderStatus, CouponCode,
       DiscountAmount, CustomerReceived, CustomerReceivedAt
FROM dbo.Orders
WHERE UserId = @UserId
AND OrderId = @OrderId;";

            await using var command =
                new SqlCommand(sql, connection);

            command.Parameters.AddWithValue("@UserId", userId);
            command.Parameters.AddWithValue("@OrderId", orderId);

            await using var reader =
                await command.ExecuteReaderAsync();

            if (!await reader.ReadAsync())
                return null;

            var order = ReadOrder(reader);

            await reader.CloseAsync();

            order.Items = await GetOrderItemsAsync(
                connection, order.OrderId);

            return order;
        }

        private static Order ReadOrder(SqlDataReader reader)
        {
            return new Order
            {
                OrderId = reader.GetInt32(
                    reader.GetOrdinal("OrderId")),

                UserId = reader["UserId"] == DBNull.Value
                    ? ""
                    : Convert.ToString(reader["UserId"]) ?? "",

                FullName = Convert.ToString(reader["FullName"]) ?? "",
                Email = Convert.ToString(reader["Email"]) ?? "",
                PhoneNumber = Convert.ToString(reader["PhoneNumber"]) ?? "",
                DeliveryAddress = Convert.ToString(reader["DeliveryAddress"]) ?? "",
                City = Convert.ToString(reader["City"]) ?? "",
                Province = Convert.ToString(reader["Province"]) ?? "",

                PostalCode = reader["PostalCode"] == DBNull.Value
                    ? ""
                    : Convert.ToString(reader["PostalCode"]) ?? "",

                OrderDate = reader.GetDateTime(
                    reader.GetOrdinal("OrderDate")),

                TotalAmount = reader.GetDecimal(
                    reader.GetOrdinal("TotalAmount")),

                DeliveryCharge = reader.GetDecimal(
                    reader.GetOrdinal("DeliveryCharge")),

                PaymentMethod = Convert.ToString(
                    reader["PaymentMethod"]) ?? "",

                OrderStatus = Convert.ToString(
                    reader["OrderStatus"]) ?? "",

                CouponCode = Convert.ToString(
                    reader["CouponCode"]) ?? "",

                DiscountAmount = Convert.ToDecimal(
                    reader["DiscountAmount"]),

                CustomerReceived = Convert.ToBoolean(
                    reader["CustomerReceived"]),

                CustomerReceivedAt =
                    reader["CustomerReceivedAt"] == DBNull.Value
                        ? null
                        : Convert.ToDateTime(
                            reader["CustomerReceivedAt"])
            };
        }

        private static async Task<List<OrderItem>> GetOrderItemsAsync(
            SqlConnection connection,
            int orderId)
        {
            var items = new List<OrderItem>();

            const string sql = @"
SELECT oi.OrderItemId,
       oi.OrderId,
       oi.ProductId,
       oi.Quantity,
       oi.UnitPrice,
       ISNULL(oi.ShadeName, '') AS ShadeName,
       ISNULL(p.Name, 'Product unavailable') AS ProductName,
       ISNULL(p.ImageURL, '') AS ImageUrl
FROM dbo.OrderItems oi
LEFT JOIN dbo.Products p
    ON p.ProductID = oi.ProductId
WHERE oi.OrderId = @OrderId
ORDER BY oi.OrderItemId;";

            await using var command =
                new SqlCommand(sql, connection);

            command.Parameters.AddWithValue("@OrderId", orderId);

            await using var reader =
                await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                items.Add(new OrderItem
                {
                    OrderItemId = reader.GetInt32(
                        reader.GetOrdinal("OrderItemId")),

                    OrderId = reader.GetInt32(
                        reader.GetOrdinal("OrderId")),

                    ProductId = reader.GetInt32(
                        reader.GetOrdinal("ProductId")),

                    Quantity = reader.GetInt32(
                        reader.GetOrdinal("Quantity")),

                    UnitPrice = reader.GetDecimal(
                        reader.GetOrdinal("UnitPrice")),

                    ProductName = Convert.ToString(
                        reader["ProductName"]) ?? "",

                    ImageUrl = Convert.ToString(
                        reader["ImageUrl"]) ?? "",

                    ShadeName = Convert.ToString(
                        reader["ShadeName"]) ?? ""
                });
            }

            return items;
        }
    }
}
