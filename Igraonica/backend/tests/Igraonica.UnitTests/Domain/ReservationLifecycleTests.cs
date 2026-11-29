using FluentAssertions;
using Igraonica.Domain.Entities;
using Igraonica.Domain.Enums;
using Igraonica.Domain.Exceptions;
using Igraonica.UnitTests.Helpers;
using Xunit;

namespace Igraonica.UnitTests.Domain;

public class ReservationLifecycleTests
{
    private static readonly DateTimeOffset CreatedAt = new(2026, 5, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly EventDate = new(2026, 6, 20); // subota
    private const string Razlog = "Dete se razbolelo pa odlazemo proslavu.";

    [Fact]
    public void Nova_rezervacija_ceka_potvrdu_sa_rokom_od_pet_dana_i_obracunatom_cenom()
    {
        var package = TestFactory.CreatePackage(basePrice: 12000, pricePerChild: 940);

        var reservation = TestFactory.CreateReservation(CreatedAt, EventDate, package: package);

        reservation.Status.Should().Be(ReservationStatus.PendingConfirmation);
        reservation.ConfirmationDeadline.Should().Be(CreatedAt.AddDays(5));
        reservation.TotalPrice.Should().Be(12000 + 940 * 10);
        reservation.IsActive.Should().BeTrue();
    }

    // T-05: otkazivanje sesnaest dana pre proslave
    [Fact]
    public void Otkazivanje_sesnaest_dana_pre_prolazi()
    {
        var reservation = TestFactory.CreateReservation(CreatedAt, EventDate);
        var now = new DateTimeOffset(2026, 6, 4, 10, 0, 0, TimeSpan.Zero);

        reservation.CancelByClient(Razlog, now, 15);

        reservation.Status.Should().Be(ReservationStatus.CancelledByClient);
        reservation.CancelledAt.Should().Be(now);
    }

    // T-06: otkazivanje petnaest dana pre proslave (granicni slucaj)
    [Fact]
    public void Otkazivanje_petnaest_dana_pre_granicni_slucaj_prolazi()
    {
        var reservation = TestFactory.CreateReservation(CreatedAt, EventDate);
        var now = new DateTimeOffset(2026, 6, 5, 10, 0, 0, TimeSpan.Zero);

        var akcija = () => reservation.CancelByClient(Razlog, now, 15);

        akcija.Should().NotThrow();
    }

    // T-07: otkazivanje cetrnaest dana pre proslave
    [Fact]
    public void Otkazivanje_cetrnaest_dana_pre_se_odbija()
    {
        var reservation = TestFactory.CreateReservation(CreatedAt, EventDate);
        var now = new DateTimeOffset(2026, 6, 6, 10, 0, 0, TimeSpan.Zero);

        var akcija = () => reservation.CancelByClient(Razlog, now, 15);

        akcija.Should().Throw<CancellationDeadlinePassedException>();
        reservation.Status.Should().Be(ReservationStatus.PendingConfirmation);
    }

    // T-08: otkazivanje bez razloga
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Otkazivanje_bez_razloga_se_odbija(string? reason)
    {
        var reservation = TestFactory.CreateReservation(CreatedAt, EventDate);
        var now = new DateTimeOffset(2026, 6, 4, 10, 0, 0, TimeSpan.Zero);

        var akcija = () => reservation.CancelByClient(reason!, now, 15);

        akcija.Should().Throw<CancellationReasonRequiredException>();
    }

    // T-09: razlog kraci od deset znakova
    [Theory]
    [InlineData("Kratko")]
    [InlineData("  123456789  ")]
    public void Otkazivanje_sa_kratkim_razlogom_se_odbija(string reason)
    {
        var reservation = TestFactory.CreateReservation(CreatedAt, EventDate);
        var now = new DateTimeOffset(2026, 6, 4, 10, 0, 0, TimeSpan.Zero);

        var akcija = () => reservation.CancelByClient(reason, now, 15);

        akcija.Should().Throw<CancellationReasonRequiredException>();
    }

    [Fact]
    public void Razlog_od_tacno_deset_znakova_je_dovoljan()
    {
        var reservation = TestFactory.CreateReservation(CreatedAt, EventDate);
        var now = new DateTimeOffset(2026, 6, 4, 10, 0, 0, TimeSpan.Zero);

        var akcija = () => reservation.CancelByClient("1234567890", now, 15);

        akcija.Should().NotThrow();
    }

    // T-11: rezervacija stara sest dana bez potvrde
    [Fact]
    public void Rezervacija_stara_sest_dana_bez_potvrde_istice()
    {
        var reservation = TestFactory.CreateReservation(CreatedAt, EventDate, confirmationDeadlineDays: 5);

        reservation.AutoExpire(CreatedAt.AddDays(6));

        reservation.Status.Should().Be(ReservationStatus.AutoExpired);
        reservation.IsActive.Should().BeFalse();
    }

    [Fact]
    public void Rok_za_potvrdu_tacno_na_granici_istice()
    {
        var reservation = TestFactory.CreateReservation(CreatedAt, EventDate, confirmationDeadlineDays: 5);

        reservation.AutoExpire(CreatedAt.AddDays(5));

        reservation.Status.Should().Be(ReservationStatus.AutoExpired);
    }

    // T-12: rezervacija stara cetiri dana bez potvrde
    [Fact]
    public void Rezervacija_stara_cetiri_dana_ostaje_na_cekanju()
    {
        var reservation = TestFactory.CreateReservation(CreatedAt, EventDate, confirmationDeadlineDays: 5);

        var akcija = () => reservation.AutoExpire(CreatedAt.AddDays(4));

        akcija.Should().Throw<ExpireTooEarlyException>();
        reservation.Status.Should().Be(ReservationStatus.PendingConfirmation);
    }

    // T-13: ponovno ponistavanje vec istekle rezervacije
    [Fact]
    public void Ponovno_ponistavanje_istekle_rezervacije_je_bez_dejstva()
    {
        var reservation = TestFactory.CreateReservation(CreatedAt, EventDate, confirmationDeadlineDays: 5);
        var now = CreatedAt.AddDays(6);
        reservation.AutoExpire(now);

        var akcija = () => reservation.AutoExpire(now.AddHours(1));

        akcija.Should().Throw<InvalidStateTransitionException>();
        reservation.Status.Should().Be(ReservationStatus.AutoExpired);
    }

    // T-15: potvrda nakon isteka roka
    [Fact]
    public void Potvrda_nakon_isteka_roka_se_odbija()
    {
        var reservation = TestFactory.CreateReservation(CreatedAt, EventDate, confirmationDeadlineDays: 5);

        var akcija = () => reservation.ConfirmArrival(CreatedAt.AddDays(6));

        akcija.Should().Throw<ConfirmationDeadlinePassedException>();
        reservation.Status.Should().Be(ReservationStatus.PendingConfirmation);
    }

    [Fact]
    public void Potvrda_pre_isteka_roka_prolazi()
    {
        var reservation = TestFactory.CreateReservation(CreatedAt, EventDate, confirmationDeadlineDays: 5);
        var now = CreatedAt.AddDays(3);

        reservation.ConfirmArrival(now);

        reservation.Status.Should().Be(ReservationStatus.Confirmed);
        reservation.ConfirmedAt.Should().Be(now);
    }

    [Fact]
    public void Potvrda_tacno_na_granici_roka_prolazi()
    {
        var reservation = TestFactory.CreateReservation(CreatedAt, EventDate, confirmationDeadlineDays: 5);

        reservation.ConfirmArrival(CreatedAt.AddDays(5));

        reservation.Status.Should().Be(ReservationStatus.Confirmed);
    }

    [Fact]
    public void Potvrdjena_rezervacija_se_ne_moze_ponovo_potvrditi()
    {
        var reservation = TestFactory.CreateReservation(CreatedAt, EventDate);
        reservation.ConfirmArrival(CreatedAt.AddDays(1));

        var akcija = () => reservation.ConfirmArrival(CreatedAt.AddDays(2));

        akcija.Should().Throw<InvalidStateTransitionException>();
    }

    [Fact]
    public void Potvrdjena_rezervacija_ne_istice_automatski()
    {
        var reservation = TestFactory.CreateReservation(CreatedAt, EventDate);
        reservation.ConfirmArrival(CreatedAt.AddDays(1));

        var akcija = () => reservation.AutoExpire(CreatedAt.AddDays(10));

        akcija.Should().Throw<InvalidStateTransitionException>();
        reservation.Status.Should().Be(ReservationStatus.Confirmed);
    }

    // T-16: otkazivanje vec otkazane rezervacije
    [Fact]
    public void Otkazivanje_vec_otkazane_rezervacije_se_odbija()
    {
        var reservation = TestFactory.CreateReservation(CreatedAt, EventDate);
        var now = new DateTimeOffset(2026, 6, 4, 10, 0, 0, TimeSpan.Zero);
        reservation.CancelByClient("Prvi razlog otkazivanja rezervacije.", now, 15);

        var akcija = () => reservation.CancelByClient("Drugi razlog otkazivanja rezervacije.", now, 15);

        akcija.Should().Throw<InvalidStateTransitionException>();
    }

    [Fact]
    public void Klijent_moze_da_otkaze_i_potvrdjenu_rezervaciju_u_roku()
    {
        var reservation = TestFactory.CreateReservation(CreatedAt, EventDate);
        reservation.ConfirmArrival(CreatedAt.AddDays(1));

        reservation.CancelByClient(Razlog, new DateTimeOffset(2026, 6, 1, 10, 0, 0, TimeSpan.Zero), 15);

        reservation.Status.Should().Be(ReservationStatus.CancelledByClient);
    }

    [Fact]
    public void Administrator_moze_da_otkaze_rezervaciju_i_posle_roka_za_klijenta()
    {
        var reservation = TestFactory.CreateReservation(CreatedAt, EventDate);
        reservation.ConfirmArrival(CreatedAt.AddDays(1));

        reservation.CancelByAdmin(new DateTimeOffset(2026, 6, 18, 10, 0, 0, TimeSpan.Zero));

        reservation.Status.Should().Be(ReservationStatus.CancelledByAdmin);
    }

    [Theory]
    [InlineData(ReservationStatus.AutoExpired)]
    [InlineData(ReservationStatus.Completed)]
    [InlineData(ReservationStatus.CancelledByClient)]
    [InlineData(ReservationStatus.CancelledByAdmin)]
    public void Rezervacija_u_zavrsnom_stanju_se_ne_moze_otkazati(ReservationStatus zavrsnoStanje)
    {
        var reservation = TestFactory.CreateReservationInStatus(zavrsnoStanje, CreatedAt, EventDate);

        var akcija = () => reservation.CancelByAdmin(CreatedAt.AddDays(10));

        akcija.Should().Throw<InvalidStateTransitionException>();
        reservation.Status.Should().Be(zavrsnoStanje);
    }

    [Fact]
    public void Zavrsavanje_proslave_pre_datuma_se_odbija()
    {
        var reservation = TestFactory.CreateReservation(CreatedAt, EventDate, confirmationDeadlineDays: 5);
        reservation.ConfirmArrival(CreatedAt.AddDays(1));

        var akcija = () => reservation.Complete(CreatedAt.AddDays(1));

        akcija.Should().Throw<CompleteTooEarlyException>();
    }

    [Fact]
    public void Zavrsavanje_proslave_posle_datuma_prolazi()
    {
        var reservation = TestFactory.CreateReservation(CreatedAt, EventDate, confirmationDeadlineDays: 5);
        reservation.ConfirmArrival(CreatedAt.AddDays(1));

        reservation.Complete(new DateTimeOffset(EventDate.ToDateTime(TimeOnly.MinValue).AddDays(1), TimeSpan.Zero));

        reservation.Status.Should().Be(ReservationStatus.Completed);
    }

    [Fact]
    public void Nepotvrdjena_rezervacija_se_ne_moze_oznaciti_kao_odrzana()
    {
        var reservation = TestFactory.CreateReservation(CreatedAt, EventDate);

        var akcija = () => reservation.Complete(CreatedAt.AddDays(60));

        akcija.Should().Throw<InvalidStateTransitionException>();
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    public void Kreiranje_rezervacije_za_danas_ili_prosli_datum_se_odbija(int daysFromToday)
    {
        var datum = DateOnly.FromDateTime(CreatedAt.Date).AddDays(daysFromToday);

        var akcija = () => TestFactory.CreateReservation(CreatedAt, datum);

        akcija.Should().Throw<InvalidReservationDateException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(15)]
    public void Kreiranje_rezervacije_sa_neispravnim_uzrastom_se_odbija(int childAge)
    {
        var akcija = () => Reservation.Create(Guid.NewGuid(), "Marko", childAge, EventDate, Guid.NewGuid(),
            5, TestFactory.CreatePackage(), CreatedAt, 5);

        akcija.Should().Throw<DomainValidationException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(41)]
    public void Kreiranje_rezervacije_sa_neispravnim_brojem_dece_se_odbija(int numberOfChildren)
    {
        var akcija = () => Reservation.Create(Guid.NewGuid(), "Marko", 6, EventDate, Guid.NewGuid(),
            numberOfChildren, TestFactory.CreatePackage(), CreatedAt, 5);

        akcija.Should().Throw<DomainValidationException>();
    }

    [Fact]
    public void Kreiranje_rezervacije_bez_imena_deteta_se_odbija()
    {
        var akcija = () => Reservation.Create(Guid.NewGuid(), "  ", 6, EventDate, Guid.NewGuid(),
            10, TestFactory.CreatePackage(), CreatedAt, 5);

        akcija.Should().Throw<DomainValidationException>();
    }
}
