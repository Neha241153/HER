using HER.Models;

namespace HER.Services
{
    public class WishlistService
    {
        private readonly List<Product> _items = new();

        public IReadOnlyList<Product> Items => _items;
        public event Action? OnWishlistChanged;

        public bool Contains(int productId) =>
            _items.Any(item => item.Id == productId);

        public void Toggle(Product product)
        {
            var existing = _items.FirstOrDefault(item => item.Id == product.Id);

            if (existing == null)
            {
                _items.Add(product);
            }
            else
            {
                _items.Remove(existing);
            }

            OnWishlistChanged?.Invoke();
        }

        public void Remove(int productId)
        {
            _items.RemoveAll(item => item.Id == productId);
            OnWishlistChanged?.Invoke();
        }
    }
}
