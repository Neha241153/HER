using HER.Models;
using Microsoft.Data.SqlClient;
using System.Data;

namespace HER.Services;

public sealed class StoreManagementService
{
    private readonly string _cs;
    public StoreManagementService(IConfiguration configuration) => _cs = configuration.GetConnectionString("DefaultConnection") ?? throw new InvalidOperationException("DefaultConnection was not found.");

    public async Task EnsureSchemaAsync()
    {
        const string sql = @"
IF OBJECT_ID('dbo.Coupons','U') IS NULL CREATE TABLE dbo.Coupons(
 CouponId int IDENTITY PRIMARY KEY, Code nvarchar(40) NOT NULL UNIQUE, DiscountType nvarchar(20) NOT NULL,
 DiscountValue decimal(18,2) NOT NULL, MinimumOrderAmount decimal(18,2) NOT NULL DEFAULT 0,
 ExpiryDate datetime2 NULL, IsActive bit NOT NULL DEFAULT 1, CreatedAt datetime2 NOT NULL DEFAULT SYSUTCDATETIME());
IF OBJECT_ID('dbo.ProductReviews','U') IS NULL CREATE TABLE dbo.ProductReviews(
 ReviewId int IDENTITY PRIMARY KEY, ProductId int NOT NULL, UserId nvarchar(450) NOT NULL,
 Rating int NOT NULL CHECK(Rating BETWEEN 1 AND 5), ReviewText nvarchar(1000) NOT NULL,
 CreatedAt datetime2 NOT NULL DEFAULT SYSUTCDATETIME(), CONSTRAINT FK_ProductReviews_Products FOREIGN KEY(ProductId) REFERENCES dbo.Products(ProductID),
 CONSTRAINT FK_ProductReviews_Users FOREIGN KEY(UserId) REFERENCES dbo.AspNetUsers(Id), CONSTRAINT UQ_ProductReview_User_Product UNIQUE(ProductId,UserId));
IF OBJECT_ID('dbo.SupportTickets','U') IS NULL CREATE TABLE dbo.SupportTickets(
 TicketId int IDENTITY PRIMARY KEY, UserId nvarchar(450) NULL, CustomerName nvarchar(100) NOT NULL,
 Email nvarchar(256) NOT NULL, Subject nvarchar(150) NOT NULL, Message nvarchar(2000) NOT NULL,
 Status nvarchar(30) NOT NULL DEFAULT 'Open', AdminReply nvarchar(2000) NULL,
 CreatedAt datetime2 NOT NULL DEFAULT SYSUTCDATETIME(), RepliedAt datetime2 NULL,
 CONSTRAINT FK_SupportTickets_Users FOREIGN KEY(UserId) REFERENCES dbo.AspNetUsers(Id));";
        await using var c = new SqlConnection(_cs); await c.OpenAsync(); await using var cmd = new SqlCommand(sql,c); await cmd.ExecuteNonQueryAsync();
    }

    public async Task SaveProductAsync(Product p)
    {
        if (string.IsNullOrWhiteSpace(p.Name) || p.Price < 0 || p.StockQuantity < 0) throw new InvalidOperationException("Enter a product name, a valid price and non-negative stock.");
        await using var c = new SqlConnection(_cs); await c.OpenAsync();
        var sql = p.Id == 0
          ? "INSERT dbo.Products(Name,Description,Price,Category,ImageURL,StockQuantity) VALUES(@n,@d,@p,@c,@i,@s)"
          : "UPDATE dbo.Products SET Name=@n,Description=@d,Price=@p,Category=@c,ImageURL=@i,StockQuantity=@s WHERE ProductID=@id";
        await using var cmd = new SqlCommand(sql,c); AddProductParams(cmd,p); if(p.Id!=0) cmd.Parameters.Add("@id",SqlDbType.Int).Value=p.Id; await cmd.ExecuteNonQueryAsync();
    }
    private static void AddProductParams(SqlCommand cmd, Product p)
    {
        cmd.Parameters.Add("@n",SqlDbType.NVarChar,150).Value=p.Name; cmd.Parameters.Add("@d",SqlDbType.NVarChar,-1).Value=p.Description ?? "";
        cmd.Parameters.Add("@p",SqlDbType.Decimal).Value=p.Price; cmd.Parameters["@p"].Precision=18; cmd.Parameters["@p"].Scale=2;
        cmd.Parameters.Add("@c",SqlDbType.NVarChar,80).Value=p.Category; cmd.Parameters.Add("@i",SqlDbType.NVarChar,500).Value=p.Image ?? ""; cmd.Parameters.Add("@s",SqlDbType.Int).Value=p.StockQuantity;
    }
    public async Task DeleteProductAsync(int id)
    {
        await using var c=new SqlConnection(_cs); await c.OpenAsync();
        await using var check=new SqlCommand("SELECT COUNT(*) FROM dbo.OrderItems WHERE ProductId=@id",c); check.Parameters.Add("@id",SqlDbType.Int).Value=id;
        if(Convert.ToInt32(await check.ExecuteScalarAsync())>0) throw new InvalidOperationException("This product is part of an order and cannot be deleted. Set its stock to zero instead.");
        await using var cmd=new SqlCommand("DELETE dbo.Products WHERE ProductID=@id",c); cmd.Parameters.Add("@id",SqlDbType.Int).Value=id; await cmd.ExecuteNonQueryAsync();
    }
    public async Task<List<Order>> GetAllOrdersAsync()
    {
        var list=new List<Order>(); await using var c=new SqlConnection(_cs); await c.OpenAsync();
        const string sql="SELECT OrderId,UserId,FullName,Email,PhoneNumber,DeliveryAddress,City,Province,PostalCode,OrderDate,TotalAmount,PaymentMethod,OrderStatus FROM dbo.Orders ORDER BY OrderDate DESC";
        await using var cmd=new SqlCommand(sql,c); await using var r=await cmd.ExecuteReaderAsync();
        while(await r.ReadAsync()) list.Add(new Order { OrderId=r.GetInt32(0),UserId=r.IsDBNull(1)?"":r.GetString(1),FullName=r.GetString(2),Email=r.GetString(3),PhoneNumber=r.GetString(4),DeliveryAddress=r.GetString(5),City=r.GetString(6),Province=r.GetString(7),PostalCode=r.IsDBNull(8)?"":r.GetString(8),OrderDate=r.GetDateTime(9),TotalAmount=r.GetDecimal(10),PaymentMethod=r.GetString(11),OrderStatus=r.GetString(12)});
        return list;
    }
    public async Task UpdateOrderStatusAsync(int id,string status)
    {
        string[] allowed={"Placed","Confirmed","Processing","Dispatched","Out for Delivery","Delivered","Cancelled"}; if(!allowed.Contains(status)) throw new InvalidOperationException("Invalid order status.");
        await using var c=new SqlConnection(_cs); await c.OpenAsync(); await using var cmd=new SqlCommand("UPDATE dbo.Orders SET OrderStatus=@s WHERE OrderId=@id",c); cmd.Parameters.Add("@s",SqlDbType.NVarChar,50).Value=status; cmd.Parameters.Add("@id",SqlDbType.Int).Value=id; if(await cmd.ExecuteNonQueryAsync()==0) throw new InvalidOperationException("Order not found.");
    }
    public async Task SaveCouponAsync(string code,string type,decimal value,decimal minimum,DateTime? expiry)
    {
        code=code.Trim().ToUpperInvariant(); if(code.Length<3 || value<=0 || (type=="Percentage" && value>100) || minimum<0) throw new InvalidOperationException("Enter valid coupon details.");
        await EnsureSchemaAsync(); await using var c=new SqlConnection(_cs); await c.OpenAsync();
        const string sql="IF EXISTS(SELECT 1 FROM dbo.Coupons WHERE Code=@code) UPDATE dbo.Coupons SET DiscountType=@type,DiscountValue=@value,MinimumOrderAmount=@min,ExpiryDate=@expiry,IsActive=1 WHERE Code=@code ELSE INSERT dbo.Coupons(Code,DiscountType,DiscountValue,MinimumOrderAmount,ExpiryDate) VALUES(@code,@type,@value,@min,@expiry)";
        await using var cmd=new SqlCommand(sql,c); cmd.Parameters.Add("@code",SqlDbType.NVarChar,40).Value=code; cmd.Parameters.Add("@type",SqlDbType.NVarChar,20).Value=type; cmd.Parameters.Add("@value",SqlDbType.Decimal).Value=value; cmd.Parameters.Add("@min",SqlDbType.Decimal).Value=minimum; cmd.Parameters.Add("@expiry",SqlDbType.DateTime2).Value=expiry.HasValue?(object)expiry.Value:DBNull.Value; await cmd.ExecuteNonQueryAsync();
    }
    public async Task<(bool Valid,string Message,decimal Discount)> ValidateCouponAsync(string code,decimal subtotal)
    {
        await EnsureSchemaAsync(); await using var c=new SqlConnection(_cs); await c.OpenAsync();
        const string sql="SELECT DiscountType,DiscountValue,MinimumOrderAmount,ExpiryDate,IsActive FROM dbo.Coupons WHERE Code=@code";
        await using var cmd=new SqlCommand(sql,c); cmd.Parameters.Add("@code",SqlDbType.NVarChar,40).Value=code.Trim().ToUpperInvariant(); await using var r=await cmd.ExecuteReaderAsync();
        if(!await r.ReadAsync()) return(false,"Coupon code not found.",0); if(!r.GetBoolean(4)) return(false,"This coupon is inactive.",0); if(!r.IsDBNull(3)&&r.GetDateTime(3).Date<DateTime.UtcNow.Date) return(false,"This coupon has expired.",0); if(subtotal<r.GetDecimal(2)) return(false,$"Minimum order amount is Rs. {r.GetDecimal(2):N0}.",0);
        var discount=r.GetString(0)=="Percentage"?subtotal*r.GetDecimal(1)/100m:r.GetDecimal(1); discount=Math.Min(subtotal,Math.Round(discount,2)); return(true,$"Coupon applied. You saved Rs. {discount:N0}.",discount);
    }
    public async Task<List<ProductReviewView>> GetReviewsAsync(int productId)
    {
        await EnsureSchemaAsync(); var list=new List<ProductReviewView>(); await using var c=new SqlConnection(_cs); await c.OpenAsync();
        const string sql=@"SELECT r.Rating,r.ReviewText,r.CreatedAt,u.FullName,u.UserName FROM dbo.ProductReviews r JOIN dbo.AspNetUsers u ON u.Id=r.UserId WHERE r.ProductId=@id ORDER BY r.CreatedAt DESC";
        await using var cmd=new SqlCommand(sql,c); cmd.Parameters.Add("@id",SqlDbType.Int).Value=productId; await using var r=await cmd.ExecuteReaderAsync(); while(await r.ReadAsync()) list.Add(new ProductReviewView{Rating=r.GetInt32(0),ReviewText=r.GetString(1),CreatedAt=r.GetDateTime(2),CustomerName=!r.IsDBNull(3)&&r.GetString(3)!=""?r.GetString(3):r.GetString(4)}); return list;
    }

    public async Task<bool> CanReviewAsync(int productId, string userId)
    {
        await EnsureSchemaAsync();

        await using var c = new SqlConnection(_cs);
        await c.OpenAsync();

        const string sql = @"
        SELECT CASE
            WHEN EXISTS
            (
                SELECT 1
                FROM dbo.Orders o
                INNER JOIN dbo.OrderItems i
                    ON i.OrderId = o.OrderId
                WHERE o.UserId = @u
                  AND i.ProductId = @p
                  AND o.OrderStatus = 'Delivered'
            )
            AND NOT EXISTS
            (
                SELECT 1
                FROM dbo.ProductReviews
                WHERE ProductId = @p
                  AND UserId = @u
            )
            THEN 1
            ELSE 0
        END;";

        await using var cmd = new SqlCommand(sql, c);

        cmd.Parameters.Add("@u", SqlDbType.NVarChar, 450).Value = userId;
        cmd.Parameters.Add("@p", SqlDbType.Int).Value = productId;

        return Convert.ToInt32(await cmd.ExecuteScalarAsync()) == 1;
    }
    public async Task<(string Email, string Name)?> GetOrderCustomerAsync(int orderId)
    {
        const string sql = @"
        SELECT Email, FullName
        FROM dbo.Orders
        WHERE OrderId = @id;";

        await using var connection = new SqlConnection(_cs);
        await connection.OpenAsync();

        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@id", SqlDbType.Int).Value = orderId;

        await using var reader = await command.ExecuteReaderAsync();

        if (!await reader.ReadAsync())
            return null;

        return (reader.GetString(0), reader.GetString(1));
    }
    public async Task<List<string>> GetActiveNewsletterSubscribersAsync()
    {
        const string sql = @"
        SELECT Email
        FROM dbo.NewsletterSubscribers
        WHERE IsActive = 1;";

        var emails = new List<string>();

        await using var connection = new SqlConnection(_cs);
        await connection.OpenAsync();

        await using var command = new SqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            emails.Add(reader.GetString(0));
        }

        return emails;
    }
    public async Task AddReviewAsync(int productId,string userId,int rating,string review)
    {
        if(rating<1||rating>5||string.IsNullOrWhiteSpace(review)) throw new InvalidOperationException("Choose a rating and enter a review."); if(!await CanReviewAsync(productId,userId)) throw new InvalidOperationException("Only customers with a delivered order can review this product, and only one review is allowed per product.");
        await using var c=new SqlConnection(_cs); await c.OpenAsync(); await using var cmd=new SqlCommand("INSERT dbo.ProductReviews(ProductId,UserId,Rating,ReviewText) VALUES(@p,@u,@r,@t)",c); cmd.Parameters.Add("@p",SqlDbType.Int).Value=productId; cmd.Parameters.Add("@u",SqlDbType.NVarChar,450).Value=userId; cmd.Parameters.Add("@r",SqlDbType.Int).Value=rating; cmd.Parameters.Add("@t",SqlDbType.NVarChar,1000).Value=review.Trim(); await cmd.ExecuteNonQueryAsync();
    }
    public async Task<int> CreateSupportTicketAsync(string? userId,string name,string email,string subject,string message)
    {
        await EnsureSchemaAsync(); await using var c=new SqlConnection(_cs); await c.OpenAsync(); const string sql="INSERT dbo.SupportTickets(UserId,CustomerName,Email,Subject,Message) OUTPUT INSERTED.TicketId VALUES(@u,@n,@e,@s,@m)"; await using var cmd=new SqlCommand(sql,c); cmd.Parameters.Add("@u",SqlDbType.NVarChar,450).Value=string.IsNullOrWhiteSpace(userId)?DBNull.Value:userId; cmd.Parameters.Add("@n",SqlDbType.NVarChar,100).Value=name; cmd.Parameters.Add("@e",SqlDbType.NVarChar,256).Value=email; cmd.Parameters.Add("@s",SqlDbType.NVarChar,150).Value=subject; cmd.Parameters.Add("@m",SqlDbType.NVarChar,2000).Value=message; return Convert.ToInt32(await cmd.ExecuteScalarAsync());
    }
    public async Task<List<SupportTicket>> GetSupportTicketsAsync()
    {
        await EnsureSchemaAsync(); var list=new List<SupportTicket>(); await using var c=new SqlConnection(_cs); await c.OpenAsync(); await using var cmd=new SqlCommand("SELECT TicketId,CustomerName,Email,Subject,Message,Status,AdminReply,CreatedAt FROM dbo.SupportTickets ORDER BY CreatedAt DESC",c); await using var r=await cmd.ExecuteReaderAsync(); while(await r.ReadAsync()) list.Add(new SupportTicket{TicketId=r.GetInt32(0),CustomerName=r.GetString(1),Email=r.GetString(2),Subject=r.GetString(3),Message=r.GetString(4),Status=r.GetString(5),AdminReply=r.IsDBNull(6)?"":r.GetString(6),CreatedAt=r.GetDateTime(7)}); return list;
    }
    public async Task<List<SupportTicket>> GetCustomerTicketsAsync(string userId)
    {
        await EnsureSchemaAsync(); var list=new List<SupportTicket>(); await using var c=new SqlConnection(_cs); await c.OpenAsync();
        await using var cmd=new SqlCommand("SELECT TicketId,CustomerName,Email,Subject,Message,Status,AdminReply,CreatedAt FROM dbo.SupportTickets WHERE UserId=@u ORDER BY CreatedAt DESC",c); cmd.Parameters.Add("@u",SqlDbType.NVarChar,450).Value=userId; await using var r=await cmd.ExecuteReaderAsync(); while(await r.ReadAsync()) list.Add(new SupportTicket{TicketId=r.GetInt32(0),CustomerName=r.GetString(1),Email=r.GetString(2),Subject=r.GetString(3),Message=r.GetString(4),Status=r.GetString(5),AdminReply=r.IsDBNull(6)?"":r.GetString(6),CreatedAt=r.GetDateTime(7)}); return list;
    }
    public async Task ReplyToTicketAsync(int id,string reply,string status)
    {
        if(string.IsNullOrWhiteSpace(reply)) throw new InvalidOperationException("Enter a reply."); if(status!="Open"&&status!="In Progress"&&status!="Resolved") throw new InvalidOperationException("Invalid ticket status."); await using var c=new SqlConnection(_cs); await c.OpenAsync(); await using var cmd=new SqlCommand("UPDATE dbo.SupportTickets SET AdminReply=@r,Status=@s,RepliedAt=SYSUTCDATETIME() WHERE TicketId=@id",c); cmd.Parameters.Add("@r",SqlDbType.NVarChar,2000).Value=reply.Trim(); cmd.Parameters.Add("@s",SqlDbType.NVarChar,30).Value=status; cmd.Parameters.Add("@id",SqlDbType.Int).Value=id; await cmd.ExecuteNonQueryAsync();
    }
    public async Task<(int Products,int Orders,int Customers,decimal Revenue)> GetDashboardStatsAsync()
    {
        await using var c=new SqlConnection(_cs); await c.OpenAsync(); const string sql=@"SELECT (SELECT COUNT(*) FROM dbo.Products),(SELECT COUNT(*) FROM dbo.Orders),(SELECT COUNT(*) FROM dbo.AspNetUsers),(SELECT ISNULL(SUM(TotalAmount),0) FROM dbo.Orders WHERE OrderStatus<>'Cancelled')"; await using var cmd=new SqlCommand(sql,c); await using var r=await cmd.ExecuteReaderAsync(); await r.ReadAsync(); return(r.GetInt32(0),r.GetInt32(1),r.GetInt32(2),r.GetDecimal(3));
    }
}

public sealed class ProductReviewView { public int Rating{get;set;} public string ReviewText{get;set;}=""; public DateTime CreatedAt{get;set;} public string CustomerName{get;set;}=""; }
public sealed class SupportTicket { public int TicketId{get;set;} public string CustomerName{get;set;}=""; public string Email{get;set;}=""; public string Subject{get;set;}=""; public string Message{get;set;}=""; public string Status{get;set;}="Open"; public string AdminReply{get;set;}=""; public DateTime CreatedAt{get;set;} }
