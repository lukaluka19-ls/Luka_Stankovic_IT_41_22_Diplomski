using FluentAssertions;
using Igraonica.Application.Options;
using Igraonica.Application.Services;
using Igraonica.Domain.Enums;
using Igraonica.Domain.Exceptions;
using Igraonica.Domain.Repositories;
using Igraonica.UnitTests.Helpers;
using Microsoft.Extensions.Options;
using NSubstitute;
using Xunit;

namespace Igraonica.UnitTests.Application;

public class AvailabilityAndStatisticsTests
{
    private readonly IReservationRepository _reservations = Substitute.For<IReservationRepository>();
    private readonly IPackageRepository _packages = Substitute.For<IPackageRepository>();
    private readonly IAuditLogRepository _auditLogs = Substitute.For<IAuditLogRepository>();

    private static readonly DateOnly Petak = new(2026, 6, 19);
    private static readonly DateOnly Subota = new(2026, 6, 20);
    private static readonly DateOnly Nedelja = new(2026, 6, 21);

    private AvailabilityService Availability() =>
        new(_reservations, Options.Create(new BusinessRulesOptions()));

    private void Booked(Dictionary<DateOnly, IReadOnlyList<Guid>> booked) =>
        _reservations.GetBookedTimeSlotsInRangeAsync(Arg.Any<DateOnly>(), Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns(booked);

    [Fact]
    public async Task Dostupnost_vraca_kapacitet_jedan_radnim_danom_i_tri_vikendom()
    {
        Booked([]);

        var days = await Availability().GetAvailabilityAsync(Petak, Nedelja, CancellationToken.None);

        days.Should().HaveCount(3);
        days.Select(d => d.Capacity).Should().Equal(1, 3, 3);
        days.Select(d => d.IsWeekend).Should().Equal(false, true, true);
        days.Should().OnlyContain(d => d.Remaining == d.Capacity);
    }

    [Fact]
    public async Task Dostupnost_umanjuje_slobodna_mesta_i_vraca_zauzete_termine()
    {
        var termin = Guid.NewGuid();
        Booked(new() { [Subota] = [termin] , [Petak] = [Guid.NewGuid()] });

        var days = await Availability().GetAvailabilityAsync(Petak, Subota, CancellationToken.None);

        days[0].Remaining.Should().Be(0);
        days[1].Booked.Should().Be(1);
        days[1].Remaining.Should().Be(2);
        days[1].BookedTimeSlotIds.Should().Equal(termin);
    }

    [Fact]
    public async Task Dostupnost_prihvata_obrnut_raspon_datuma()
    {
        Booked([]);

        var days = await Availability().GetAvailabilityAsync(Nedelja, Petak, CancellationToken.None);

        days.First().Date.Should().Be(Petak);
        days.Last().Date.Should().Be(Nedelja);
    }

    [Fact]
    public async Task Dostupnost_odbija_raspon_duzi_od_godinu_dana()
    {
        var akcija = () => Availability().GetAvailabilityAsync(Petak, Petak.AddDays(400), CancellationToken.None);

        await akcija.Should().ThrowAsync<DomainValidationException>();
    }

    [Fact]
    public async Task Statistika_racuna_brojeve_po_stanju_prihod_i_popularnost_paketa()
    {
        var osnovni = TestFactory.CreatePackage();
        var drugi = TestFactory.CreatePackage();
        _packages.GetAllAsync(Arg.Any<CancellationToken>()).Returns([osnovni, drugi]);
        _reservations.GetSummaryAsync(Arg.Any<CancellationToken>()).Returns(
        [
            new ReservationSummaryRow(ReservationStatus.Confirmed, osnovni.Id, 2, 36000),
            new ReservationSummaryRow(ReservationStatus.Completed, osnovni.Id, 1, 18000),
            new ReservationSummaryRow(ReservationStatus.PendingConfirmation, drugi.Id, 1, 20000),
            new ReservationSummaryRow(ReservationStatus.CancelledByClient, drugi.Id, 1, 20000),
        ]);
        var sut = new AdminService(_reservations, _packages, _auditLogs);

        var stats = await sut.GetStatisticsAsync(CancellationToken.None);

        stats.TotalReservations.Should().Be(5);
        stats.Confirmed.Should().Be(2);
        stats.PendingConfirmation.Should().Be(1);
        stats.CancelledByClient.Should().Be(1);
        stats.TotalRevenue.Should().Be(54000);
        stats.PopularPackages.First().Count.Should().Be(3);
    }
}
