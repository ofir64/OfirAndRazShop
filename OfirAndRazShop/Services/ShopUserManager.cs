using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using OfirAndRazShop.Data;

namespace OfirAndRazShop.Services
{
    // Every newly registered user automatically gets the "Customer" role
    public class ShopUserManager : UserManager<IdentityUser>
    {
        public ShopUserManager(
            IUserStore<IdentityUser> store,
            IOptions<IdentityOptions> optionsAccessor,
            IPasswordHasher<IdentityUser> passwordHasher,
            IEnumerable<IUserValidator<IdentityUser>> userValidators,
            IEnumerable<IPasswordValidator<IdentityUser>> passwordValidators,
            ILookupNormalizer keyNormalizer,
            IdentityErrorDescriber errors,
            IServiceProvider services,
            ILogger<UserManager<IdentityUser>> logger)
            : base(store, optionsAccessor, passwordHasher, userValidators,
                   passwordValidators, keyNormalizer, errors, services, logger)
        {
        }

        public override async Task<IdentityResult> CreateAsync(IdentityUser user, string password)
        {
            var result = await base.CreateAsync(user, password);
            if (result.Succeeded)
                await AddToRoleAsync(user, DbSeeder.CustomerRole);
            return result;
        }
    }
}