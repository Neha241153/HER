using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace HER.Data
{
    public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : IdentityDbContext<ApplicationUser>(options)
    {
        public DbSet<HER.Models.Order> Orders => Set<HER.Models.Order>();
        public DbSet<HER.Models.OrderItem> OrderItems => Set<HER.Models.OrderItem>();
    }
}
