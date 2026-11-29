using FluentAssertions;
using Igraonica.Domain.Entities;
using Igraonica.Domain.Exceptions;
using Xunit;

namespace Igraonica.UnitTests.Domain;

public class TokenAndTimeSlotTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Token_za_osvezavanje_je_aktivan_pre_isteka()
    {
        var token = RefreshToken.Create(Guid.NewGuid(), "vrednost", Now, lifetimeDays: 7);

        token.IsActive(Now.AddDays(6)).Should().BeTrue();
    }

    [Fact]
    public void Token_za_osvezavanje_nije_aktivan_posle_isteka()
    {
        var token = RefreshToken.Create(Guid.NewGuid(), "vrednost", Now, lifetimeDays: 7);

        token.IsActive(Now.AddDays(7)).Should().BeFalse();
    }

    [Fact]
    public void Opozvan_token_za_osvezavanje_nije_aktivan()
    {
        var token = RefreshToken.Create(Guid.NewGuid(), "vrednost", Now, lifetimeDays: 7);

        token.Revoke(Now.AddMinutes(1));

        token.IsActive(Now.AddMinutes(2)).Should().BeFalse();
    }

    [Fact]
    public void Termin_ciji_kraj_nije_posle_pocetka_se_odbija()
    {
        var akcija = () => TimeSlot.Create(new TimeOnly(12, 0), new TimeOnly(10, 0), "Neispravan termin");

        akcija.Should().Throw<DomainValidationException>();
    }

    [Fact]
    public void Otkazivanje_belezi_razlog_bez_razmaka_na_krajevima()
    {
        var cancellation = ReservationCancellation.Create(Guid.NewGuid(), "  Dete je bolesno.  ", Now, Guid.NewGuid());

        cancellation.Reason.Should().Be("Dete je bolesno.");
    }
}
