using System.Text.Json;
using Microsoft.JSInterop;

namespace HER.Services
{
    public class CartService
    {
        private const string StorageKey = "her.cart";

        private readonly IJSRuntime _jsRuntime;
        private readonly ILogger<CartService> _logger;
        private bool _isInitialized;

        public CartService(
            IJSRuntime jsRuntime,
            ILogger<CartService> logger)
        {
            _jsRuntime = jsRuntime;
            _logger = logger;
        }

        public List<CartItem> Items { get; private set; } = new();

        public event Action? OnCartChanged;

        public int TotalItems => Items.Sum(item => item.Quantity);

        public decimal Subtotal =>
            Items.Sum(item => item.Price * item.Quantity);

        public async Task InitializeAsync()
        {
            if (_isInitialized)
                return;

            var savedCart = await _jsRuntime.InvokeAsync<string?>(
                "localStorage.getItem", StorageKey);

            if (!string.IsNullOrWhiteSpace(savedCart))
            {
                try
                {
                    Items = JsonSerializer.Deserialize<List<CartItem>>(
                        savedCart) ?? new();

                    Items.RemoveAll(item =>
                        item.ProductId <= 0 || item.Quantity <= 0);
                }
                catch (JsonException exception)
                {
                    _logger.LogWarning(
                        exception, "Discarding invalid saved cart data.");

                    await _jsRuntime.InvokeVoidAsync(
                        "localStorage.removeItem", StorageKey);
                }
            }

            _isInitialized = true;
            NotifyStateChanged();
        }

        public async Task AddToCart(
            int productId,
            string name,
            decimal price,
            string image,
            int quantity = 1,
            string shadeName = "")
        {
            if (productId <= 0 || quantity <= 0)
                throw new ArgumentOutOfRangeException(
                    nameof(quantity), "Product and quantity must be valid.");

            shadeName = shadeName?.Trim() ?? "";

            var existingItem = Items.FirstOrDefault(item =>
                item.ProductId == productId &&
                string.Equals(
                    item.ShadeName ?? "",
                    shadeName,
                    StringComparison.OrdinalIgnoreCase));

            if (existingItem != null)
            {
                existingItem.Quantity += quantity;
            }
            else
            {
                Items.Add(new CartItem
                {
                    ProductId = productId,
                    Name = name,
                    Price = price,
                    Image = image,
                    Quantity = quantity,
                    ShadeName = shadeName
                });
            }

            await PersistAsync();
            NotifyStateChanged();
        }

        public async Task IncreaseQuantity(
            int productId, string shadeName = "")
        {
            var item = FindItem(productId, shadeName);

            if (item == null)
                return;

            item.Quantity++;

            await PersistAsync();
            NotifyStateChanged();
        }

        public async Task DecreaseQuantity(
            int productId, string shadeName = "")
        {
            var item = FindItem(productId, shadeName);

            if (item == null)
                return;

            if (item.Quantity > 1)
                item.Quantity--;
            else
                Items.Remove(item);

            await PersistAsync();
            NotifyStateChanged();
        }

        public async Task RemoveItem(
            int productId, string shadeName = "")
        {
            var item = FindItem(productId, shadeName);

            if (item == null)
                return;

            Items.Remove(item);

            await PersistAsync();
            NotifyStateChanged();
        }

        public async Task ClearCart()
        {
            Items.Clear();

            await PersistAsync();
            NotifyStateChanged();
        }

        private CartItem? FindItem(int productId, string shadeName)
        {
            shadeName = shadeName?.Trim() ?? "";

            return Items.FirstOrDefault(item =>
                item.ProductId == productId &&
                string.Equals(
                    item.ShadeName ?? "",
                    shadeName,
                    StringComparison.OrdinalIgnoreCase));
        }

        private async Task PersistAsync()
        {
            if (!_isInitialized)
                await InitializeAsync();

            var cartJson = JsonSerializer.Serialize(Items);

            await _jsRuntime.InvokeVoidAsync(
                "localStorage.setItem", StorageKey, cartJson);
        }

        private void NotifyStateChanged() =>
            OnCartChanged?.Invoke();
    }

    public class CartItem
    {
        public int ProductId { get; set; }

        public string Name { get; set; } = "";

        public decimal Price { get; set; }

        public string Image { get; set; } = "";

        public int Quantity { get; set; }

        public string ShadeName { get; set; } = "";
    }
}