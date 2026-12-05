using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace CourseRegistration.Infrastructure.Persistence;

/// <summary>
/// Lets <c>dotnet ef</c> build the context against SQL Server when creating migrations or scripts.
/// </summary>
/// <remarks>
/// Creating a migration or a script does not connect to a database. To apply migrations, set the
/// <c>COURSEREGISTRATION_MIGRATIONS_CONNECTION</c> environment variable; the placeholder below points
/// at LocalDB and contains no credentials.
/// </remarks>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<RegistrationDbContext>
{
    private const string PlaceholderConnection = "Server=(localdb)\\mssqllocaldb;Database=CourseRegistration;Trusted_Connection=True;TrustServerCertificate=True";

    public RegistrationDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("COURSEREGISTRATION_MIGRATIONS_CONNECTION") ?? PlaceholderConnection;
        var options = new DbContextOptionsBuilder<RegistrationDbContext>()
            .UseSqlServer(connectionString)
            .Options;
        return new RegistrationDbContext(options);
    }
}
