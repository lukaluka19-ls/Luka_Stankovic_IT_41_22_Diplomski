using System.Reflection;
using System.Text.Json;
using FluentAssertions;
using Igraonica.Application.Services;
using Igraonica.Domain.Entities;
using Igraonica.Infrastructure.Services;

namespace Igraonica.IntegrationTests.Architecture;

// Provere koje ne zahtevaju bazu: smer zavisnosti izmedju slojeva, cuvanje lozinki i tajni podaci.
public class ArchitectureAndSecurityTests
{
    private static IEnumerable<string> ReferencesOf(Assembly assembly) =>
        assembly.GetReferencedAssemblies().Select(a => a.Name!);

    [Fact]
    public void Domenski_sloj_ne_zavisi_ni_od_jedne_spoljne_biblioteke()
    {
        ReferencesOf(typeof(Reservation).Assembly)
            .Should().OnlyContain(name => name.StartsWith("System") || name == "netstandard");
    }

    [Fact]
    public void Aplikativni_sloj_zavisi_od_domenskog_a_ne_od_infrastrukture()
    {
        var references = ReferencesOf(typeof(IReservationService).Assembly).ToList();

        references.Should().Contain("Igraonica.Domain");
        references.Should().NotContain(name =>
            name.StartsWith("Igraonica.Infrastructure") || name.StartsWith("Igraonica.WebAPI") ||
            name.Contains("EntityFrameworkCore") || name.Contains("Npgsql") || name.StartsWith("Microsoft.AspNetCore"));
    }

    [Fact]
    public void Infrastrukturni_sloj_ne_zavisi_od_sloja_programskog_interfejsa()
    {
        ReferencesOf(typeof(BcryptPasswordHasher).Assembly)
            .Should().NotContain(name => name.StartsWith("Igraonica.WebAPI"));
    }

    [Fact]
    public void Lozinka_se_cuva_kao_bcrypt_hes_sa_nasumicnom_solju()
    {
        var hasher = new BcryptPasswordHasher();

        var first = hasher.Hash("Lozinka123!");
        var second = hasher.Hash("Lozinka123!");

        first.Should().StartWith("$2").And.Contain("$12$").And.NotContain("Lozinka123!");
        first.Should().NotBe(second);
        hasher.Verify("Lozinka123!", first).Should().BeTrue();
        hasher.Verify("Pogresna123!", first).Should().BeFalse();
    }

    [Fact]
    public void Konfiguracija_u_izvornom_kodu_ne_sadrzi_tajne_podatke()
    {
        using var json = JsonDocument.Parse(File.ReadAllText(FindAppSettings()));
        var root = json.RootElement;

        root.GetProperty("ConnectionStrings").GetProperty("Default").GetString().Should().BeEmpty();
        root.GetProperty("Jwt").GetProperty("Key").GetString().Should().BeEmpty();
        root.GetProperty("Email").GetProperty("Username").GetString().Should().BeEmpty();
        root.GetProperty("Email").GetProperty("Password").GetString().Should().BeEmpty();
    }

    private static string FindAppSettings()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "src", "Igraonica.WebAPI", "appsettings.json");
            if (File.Exists(candidate))
                return candidate;
            dir = dir.Parent;
        }

        throw new FileNotFoundException("Nije pronadjen src/Igraonica.WebAPI/appsettings.json.");
    }
}
