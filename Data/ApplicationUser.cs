
using Microsoft.AspNetCore.Identity;

namespace HER.Data
{
    public class ApplicationUser : IdentityUser
    {
        public string FullName { get; set; } = "";

        public string AddressLine { get; set; } = "";

        public string City { get; set; } = "";

        public string Province { get; set; } = "";

        public string PostalCode { get; set; } = "";
    }
}
