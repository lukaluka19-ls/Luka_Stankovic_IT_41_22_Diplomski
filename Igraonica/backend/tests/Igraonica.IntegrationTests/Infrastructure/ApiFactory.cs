using Igraonica.Application.Abstractions;
using Igraonica.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Testcontainers.PostgreSql;

namespace Igraonica.IntegrationTests.Infrastructure;

// Za svako pokretanje testova podize se nova PostgreSQL instanca u Docker kontejneru.
// Ako je postavljena promenljiva IGRAONICA_TEST_DB, koristi se ta baza i Docker nije potreban.
// Aplikacija se pokrece u razvojnom okruzenju, pa se migracije i pocetni podaci primenjuju automatski.
public class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly string? _externalConnectionString = Environment.GetEnvironmentVariable("IGRAONICA_TEST_DB");
    private PostgreSqlContainer? _postgres;
    private string _connectionString = "";

    public TestClock Clock { get; } = new();

    public FakeEmailService Email { get; } = new();

    public async Task InitializeAsync()
    {
        if (string.IsNullOrWhiteSpace(_externalConnectionString))
        {
            _postgres = new PostgreSqlBuilder("postgres:16-alpine").WithDatabase("igraonica_test").Build();
            await _postgres.StartAsync();
            _connectionString = _postgres.GetConnectionString();
        }
        else
        {
            _connectionString = _externalConnectionString;
        }

        // Prvi pristup servisima pokrece aplikaciju, a time i migracije.
        _ = Services;
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await DisposeAsync();
        if (_postgres is not null)
            await _postgres.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:Default", _connectionString);
        builder.UseSetting("Jwt:Key", "integration-test-signing-key-at-least-32-characters");
        builder.UseSetting("RateLimit:LoginAttemptsPerMinute", "1000");

        builder.ConfigureTestServices(services =>
        {
            // Pozadinski poslovi se u testovima pozivaju rucno, a slanje poste se ne izvrsava.
            services.RemoveAll<IHostedService>();

            services.RemoveAll<IDateTimeProvider>();
            services.AddSingleton<IDateTimeProvider>(Clock);

            services.RemoveAll<IEmailService>();
            services.AddSingleton<IEmailService>(Email);
        });
    }

    // Brise sve sto su testovi napravili, a zadrzava pocetne podatke (administrator, probni roditelj, paketi, termini).
    public async Task ResetAsync()
    {
        Clock.Reset();
        Email.Reset();

        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        await db.Database.ExecuteSqlRawAsync("""
            TRUNCATE TABLE "ReservationCancellations", "Reservations", "RefreshTokens",
                "AuditLogs", "OutboxMessages";
            DELETE FROM "Users" WHERE "Email" NOT IN ('admin@joyland.local', 'roditelj@example.com');
            """);
    }

    public async Task<T> WithScopeAsync<T>(Func<IServiceProvider, Task<T>> action)
    {
        using var scope = Services.CreateScope();
        return await action(scope.ServiceProvider);
    }
}

internal static class ServiceCollectionExtensions
{
    public static void RemoveAll<T>(this IServiceCollection services)
    {
        foreach (var descriptor in services.Where(d => d.ServiceType == typeof(T)).ToList())
            services.Remove(descriptor);
    }
}

[CollectionDefinition(Name)]
public class ApiCollection : ICollectionFixture<ApiFactory>
{
    public const string Name = "Api";
}
