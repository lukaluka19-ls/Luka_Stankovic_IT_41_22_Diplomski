using FluentAssertions;
using Igraonica.Domain.Entities;
using Igraonica.Domain.Enums;
using Igraonica.Domain.Exceptions;
using Xunit;

namespace Igraonica.UnitTests.Domain;

public class PackageTests
{
    // T-14: obracun cene za sva tri tipa paketa
    [Theory]
    [InlineData(PackageType.Basic, 12000, 940, 10, 21400)]
    [InlineData(PackageType.Standard, 13000, 1100, 10, 24000)]
    [InlineData(PackageType.Premium, 18000, 1400, 10, 32000)]
    public void CalculatePrice_racuna_osnovnu_cenu_uvecanu_za_cenu_po_detetu(
        PackageType type, decimal basePrice, decimal pricePerChild, int children, decimal expected)
    {
        var package = Package.Create(type, "Test paket", "Opis", basePrice, pricePerChild);

        package.CalculatePrice(children).Should().Be(expected);
    }

    [Fact]
    public void UpdatePricing_ne_dozvoljava_negativnu_cenu()
    {
        var package = Package.Create(PackageType.Basic, "Test", "Opis", 9000, 900);

        var akcija = () => package.UpdatePricing(-100, 900);

        akcija.Should().Throw<DomainValidationException>();
    }

    [Fact]
    public void Kreiranje_paketa_sa_negativnom_cenom_se_odbija()
    {
        var akcija = () => Package.Create(PackageType.Basic, "Test", "Opis", 9000, -1);

        akcija.Should().Throw<DomainValidationException>();
    }

    [Fact]
    public void Naknadna_izmena_cenovnika_ne_menja_vec_obracunatu_cenu_rezervacije()
    {
        var package = Package.Create(PackageType.Basic, "Test", "Opis", 9000, 900);
        var reservation = Reservation.Create(
            Guid.NewGuid(), "Marko", 6, new DateOnly(2026, 6, 20), Guid.NewGuid(), 10, package,
            new DateTimeOffset(2026, 5, 1, 0, 0, 0, TimeSpan.Zero), 5);

        package.UpdatePricing(50000, 5000);

        reservation.TotalPrice.Should().Be(18000);
    }

    [Fact]
    public void Novi_paket_je_aktivan_a_moze_se_deaktivirati()
    {
        var package = Package.Create(PackageType.Basic, "Test", "Opis", 9000, 900);
        package.IsActive.Should().BeTrue();

        package.Deactivate();

        package.IsActive.Should().BeFalse();
    }
}
