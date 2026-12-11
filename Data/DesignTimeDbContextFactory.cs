using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace QuanLyKTX.Data;

// Migration generation must not run startup workers/seed or read the application's real connection.
// Applying a migration requires an explicit --connection supplied by the test-only launcher.
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<ApplicationDbContext>
{
    public ApplicationDbContext CreateDbContext(string[] args) => new(new DbContextOptionsBuilder<ApplicationDbContext>()
        .UseSqlServer("Server=127.0.0.1,1;Database=NoConnectionAllowed;Integrated Security=true;Connect Timeout=1;TrustServerCertificate=true")
        .Options);
}
