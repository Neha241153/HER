namespace HER.Models
{
    public class Order
    {
        public int OrderId { get; set; }
        public string UserId { get; set; } = "";
        public string FullName { get; set; } = "";
        public string Email { get; set; } = "";
        public string PhoneNumber { get; set; } = "";
        public string DeliveryAddress { get; set; } = "";
        public string City { get; set; } = "";
        public string Province { get; set; } = "";
        public string PostalCode { get; set; } = "";

        public DateTime OrderDate { get; set; }

        public decimal TotalAmount { get; set; }
        public decimal DeliveryCharge { get; set; }
        public decimal DiscountAmount { get; set; }

        public string PaymentMethod { get; set; } = "Cash on Delivery";
        public string OrderStatus { get; set; } = "Placed";
        public string CouponCode { get; set; } = "";

        public bool CustomerReceived { get; set; }
        public DateTime? CustomerReceivedAt { get; set; }

        public List<OrderItem> Items { get; set; } = new();
    }

    public class OrderItem
    {
        public int OrderItemId { get; set; }
        public int OrderId { get; set; }
        public int ProductId { get; set; }

        public string ProductName { get; set; } = "";
        public string ImageUrl { get; set; } = "";

        public int Quantity { get; set; }
        public decimal UnitPrice { get; set; }

        public string ShadeName { get; set; } = "";
    }
}