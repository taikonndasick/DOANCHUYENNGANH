using Microsoft.AspNetCore.Identity;

namespace QuanLyKTX.Data
{
    public static class SeedData
    {
        public static async Task InitializeAsync(IServiceProvider serviceProvider)
        {
            var roleManager = serviceProvider.GetRequiredService<RoleManager<IdentityRole>>();
            var userManager = serviceProvider.GetRequiredService<UserManager<IdentityUser>>();

            string[] roles = { "Admin", "User", "Technician" };

            foreach (var role in roles)
            {
                if (!await roleManager.RoleExistsAsync(role))
                {
                    var result = await roleManager.CreateAsync(new IdentityRole(role));
                    EnsureSucceeded(result, $"Không thể tạo vai trò {role}");
                }
            }

            await CreateUserIfMissing(userManager, "admin", "Admin@123", "Admin");
            await CreateUserIfMissing(userManager, "user", "User@123", "User");
        }

        private static async Task CreateUserIfMissing(
            UserManager<IdentityUser> userManager,
            string username,
            string password,
            string role)
        {
            var user = await userManager.FindByNameAsync(username);
            // Existing accounts belong to their users: startup must not reset
            // passwords, profile data or role assignments.
            if (user != null) return;

            user = new IdentityUser
            {
                UserName = username,
                Email = $"{username}@ktx.local",
                EmailConfirmed = true
            };

            EnsureSucceeded(await userManager.CreateAsync(user, password),
                $"Không thể tạo tài khoản {username}");
            EnsureSucceeded(await userManager.AddToRoleAsync(user, role),
                $"Không thể gán vai trò {role} cho tài khoản {username}");
        }

        private static void EnsureSucceeded(IdentityResult result, string message)
        {
            if (result.Succeeded) return;
            var errors = string.Join(", ", result.Errors.Select(e => e.Description));
            throw new InvalidOperationException($"{message}: {errors}");
        }
    }
}
