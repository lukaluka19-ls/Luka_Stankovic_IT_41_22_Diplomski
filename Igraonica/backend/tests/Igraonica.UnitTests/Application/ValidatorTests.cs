using FluentAssertions;
using Igraonica.Application.DTOs;
using Igraonica.Application.Options;
using Igraonica.Application.Validators;
using Igraonica.UnitTests.Helpers;
using Microsoft.Extensions.Options;
using Xunit;

namespace Igraonica.UnitTests.Application;

public class ValidatorTests
{
    private static readonly FakeDateTimeProvider Clock = new(new DateTimeOffset(2026, 5, 1, 9, 0, 0, TimeSpan.Zero));
    private static readonly IOptions<BusinessRulesOptions> Rules = Options.Create(new BusinessRulesOptions());
    private static readonly DateOnly Danas = new(2026, 5, 1);

    private static CreateReservationRequest Valid() =>
        new("Marko", 6, Danas.AddDays(30), Guid.NewGuid(), 10, Guid.NewGuid());

    [Fact]
    public void Ispravan_zahtev_za_rezervaciju_prolazi()
    {
        new CreateReservationRequestValidator(Rules, Clock).Validate(Valid()).IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    [InlineData(181)]
    public void Datum_proslave_van_dozvoljenog_raspona_se_odbija(int daysFromToday)
    {
        var request = Valid() with { EventDate = Danas.AddDays(daysFromToday) };

        var result = new CreateReservationRequestValidator(Rules, Clock).Validate(request);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().ContainSingle(e => e.PropertyName == nameof(CreateReservationRequest.EventDate));
    }

    [Fact]
    public void Datum_tacno_180_dana_unapred_je_dozvoljen()
    {
        var request = Valid() with { EventDate = Danas.AddDays(180) };

        new CreateReservationRequestValidator(Rules, Clock).Validate(request).IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData("", 6, 10)]
    [InlineData("Marko", 0, 10)]
    [InlineData("Marko", 15, 10)]
    [InlineData("Marko", 6, 0)]
    [InlineData("Marko", 6, 41)]
    public void Neispravni_podaci_o_detetu_ili_broju_dece_se_odbijaju(string name, int age, int children)
    {
        var request = Valid() with { ChildName = name, ChildAge = age, NumberOfChildren = children };

        new CreateReservationRequestValidator(Rules, Clock).Validate(request).IsValid.Should().BeFalse();
    }

    [Fact]
    public void Poruke_validacije_su_na_srpskom()
    {
        var request = Valid() with { ChildAge = 20 };

        var result = new CreateReservationRequestValidator(Rules, Clock).Validate(request);

        result.Errors.Single().ErrorMessage.Should().Be("Uzrast deteta mora biti izmedju 1 i 14 godina.");
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("   kratko   ", false)]
    [InlineData("Dete je bolesno.", true)]
    public void Razlog_otkazivanja_mora_imati_bar_deset_znakova(string? reason, bool expected)
    {
        var result = new CancelReservationRequestValidator(Rules).Validate(new CancelReservationRequest(reason!));

        result.IsValid.Should().Be(expected);
    }

    [Fact]
    public void Predugacak_razlog_otkazivanja_se_odbija()
    {
        var result = new CancelReservationRequestValidator(Rules).Validate(new CancelReservationRequest(new string('a', 501)));

        result.IsValid.Should().BeFalse();
    }

    [Theory]
    [InlineData("nije-adresa", "Lozinka123!", false)]
    [InlineData("ana@example.com", "kratka", false)]
    [InlineData("ana@example.com", "Lozinka123!", true)]
    public void Registracija_proverava_adresu_i_duzinu_lozinke(string email, string password, bool expected)
    {
        var request = new RegisterRequest(email, password, "Ana", "Jovanovic", "0641234567");

        new RegisterRequestValidator().Validate(request).IsValid.Should().Be(expected);
    }

    [Fact]
    public void Termin_ciji_je_kraj_pre_pocetka_ne_prolazi_validaciju()
    {
        var request = new CreateTimeSlotRequest(new TimeOnly(14, 0), new TimeOnly(12, 0), "Popodnevni");

        new CreateTimeSlotRequestValidator().Validate(request).IsValid.Should().BeFalse();
    }

    [Fact]
    public void Paket_sa_negativnom_cenom_ne_prolazi_validaciju()
    {
        var request = new UpdatePackageRequest("Osnovni", "Opis", -1, 900, true);

        new UpdatePackageRequestValidator().Validate(request).IsValid.Should().BeFalse();
    }
}
