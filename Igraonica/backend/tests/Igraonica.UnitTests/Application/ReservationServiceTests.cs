using System.Data;
using FluentAssertions;
using Igraonica.Application.Abstractions;
using Igraonica.Application.DTOs;
using Igraonica.Application.Options;
using Igraonica.Application.Services;
using Igraonica.Domain.Entities;
using Igraonica.Domain.Enums;
using Igraonica.Domain.Exceptions;
using Igraonica.Domain.Repositories;
using Igraonica.UnitTests.Helpers;
using Microsoft.Extensions.Options;
using NSubstitute;
using Xunit;

namespace Igraonica.UnitTests.Application;

public class ReservationServiceTests
{
    private readonly IReservationRepository _reservationRepository = Substitute.For<IReservationRepository>();
    private readonly IReservationCancellationRepository _cancellationRepository =
        Substitute.For<IReservationCancellationRepository>();
    private readonly IPackageRepository _packageRepository = Substitute.For<IPackageRepository>();
    private readonly ITimeSlotRepository _timeSlotRepository = Substitute.For<ITimeSlotRepository>();
    private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();
    private readonly IOutboxRepository _outbox = Substitute.For<IOutboxRepository>();
    private readonly IAuditLogRepository _auditLog = Substitute.For<IAuditLogRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly IDbContextTransactionHandle _transaction = Substitute.For<IDbContextTransactionHandle>();
    private readonly IReservationNumberGenerator _numberGenerator = Substitute.For<IReservationNumberGenerator>();
    private readonly FakeDateTimeProvider _clock = new(new DateTimeOffset(2026, 5, 1, 9, 0, 0, TimeSpan.Zero));

    private readonly User _user;
    private readonly Package _package = TestFactory.CreatePackage();
    private readonly TimeSlot _timeSlot = TestFactory.CreateTimeSlot();
    private readonly ReservationService _sut;

    private static readonly DateOnly Ponedeljak = new(2026, 6, 15);
    private static readonly DateOnly Subota = new(2026, 6, 20);

    public ReservationServiceTests()
    {
        _user = TestFactory.CreateVerifiedUser(_clock.UtcNow);

        _unitOfWork.BeginTransactionAsync(Arg.Any<IsolationLevel>(), Arg.Any<CancellationToken>()).Returns(_transaction);
        _numberGenerator.NextAsync(Arg.Any<CancellationToken>()).Returns("REZ-2026-00001");
        _userRepository.GetByIdAsync(_user.Id, Arg.Any<CancellationToken>()).Returns(_user);
        _packageRepository.GetActiveAsync(_package.Id, Arg.Any<CancellationToken>()).Returns(_package);
        _packageRepository.GetByIdAsync(_package.Id, Arg.Any<CancellationToken>()).Returns(_package);
        _packageRepository.GetAllAsync(Arg.Any<CancellationToken>()).Returns([_package]);
        _timeSlotRepository.GetByIdAsync(_timeSlot.Id, Arg.Any<CancellationToken>()).Returns(_timeSlot);
        _timeSlotRepository.GetAllAsync(Arg.Any<CancellationToken>()).Returns([_timeSlot]);

        _sut = new ReservationService(
            _reservationRepository, _cancellationRepository, _packageRepository, _timeSlotRepository,
            _userRepository, _outbox, _auditLog, _unitOfWork, _clock, _numberGenerator,
            Options.Create(new BusinessRulesOptions()));
    }

    private CreateReservationRequest Request(DateOnly date, int children = 10) =>
        new("Marko", 6, date, _timeSlot.Id, children, _package.Id);

    // T-01: prva rezervacija za radni dan
    [Fact]
    public async Task CreateAsync_kreira_rezervaciju_kada_je_dan_slobodan()
    {
        var result = await _sut.CreateAsync(Request(Ponedeljak), _user.Id, CancellationToken.None);

        result.Status.Should().Be(nameof(ReservationStatus.PendingConfirmation));
        result.ReservationNumber.Should().Be("REZ-2026-00001");
        result.TotalPrice.Should().Be(9000 + 900 * 10);
        result.ConfirmationDeadline.Should().Be(_clock.UtcNow.AddDays(5));
        result.DaysUntilDeadline.Should().Be(5);

        await _reservationRepository.Received(1).AddAsync(Arg.Any<Reservation>(), Arg.Any<CancellationToken>());
        await _transaction.Received(1).CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateAsync_koristi_nivo_izolacije_serializable()
    {
        await _sut.CreateAsync(Request(Ponedeljak), _user.Id, CancellationToken.None);

        await _unitOfWork.Received(1).BeginTransactionAsync(IsolationLevel.Serializable, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateAsync_upisuje_poruku_i_evidenciju_u_istoj_transakciji()
    {
        await _sut.CreateAsync(Request(Ponedeljak), _user.Id, CancellationToken.None);

        await _outbox.Received(1).AddAsync(
            Arg.Is<OutboxMessage>(m => m.Type == OutboxMessageType.ReservationCreated && m.Recipient == _user.Email),
            Arg.Any<CancellationToken>());
        await _auditLog.Received(1).AddAsync(
            Arg.Is<AuditLog>(a => a.Action == "CreateReservation"), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // T-02: druga rezervacija za isti radni dan
    [Fact]
    public async Task CreateAsync_odbija_kada_je_kapacitet_radnog_dana_popunjen()
    {
        _reservationRepository.CountActiveByDateAsync(Ponedeljak, Arg.Any<CancellationToken>()).Returns(1);

        var akcija = () => _sut.CreateAsync(Request(Ponedeljak), _user.Id, CancellationToken.None);

        await akcija.Should().ThrowAsync<CapacityExceededException>();
        await _reservationRepository.DidNotReceive().AddAsync(Arg.Any<Reservation>(), Arg.Any<CancellationToken>());
    }

    // T-04: cetvrta rezervacija za istu subotu
    [Fact]
    public async Task CreateAsync_odbija_cetvrtu_rezervaciju_za_subotu()
    {
        _reservationRepository.CountActiveByDateAsync(Subota, Arg.Any<CancellationToken>()).Returns(3);

        var akcija = () => _sut.CreateAsync(Request(Subota), _user.Id, CancellationToken.None);

        await akcija.Should().ThrowAsync<CapacityExceededException>();
    }

    [Fact]
    public async Task CreateAsync_odbija_vec_zauzet_termin_vikendom()
    {
        _reservationRepository.CountActiveByDateAsync(Subota, Arg.Any<CancellationToken>()).Returns(1);
        _reservationRepository.IsTimeSlotTakenAsync(Subota, _timeSlot.Id, Arg.Any<CancellationToken>()).Returns(true);

        var akcija = () => _sut.CreateAsync(Request(Subota), _user.Id, CancellationToken.None);

        await akcija.Should().ThrowAsync<TimeSlotUnavailableException>();
    }

    // T-10: rezervacija neverifikovanog korisnika
    [Fact]
    public async Task CreateAsync_odbija_neverifikovanog_korisnika()
    {
        var neverifikovan = User.Register("novi@example.com", "hash", "Ana", "Jovanovic", "0641234567", "t", _clock.UtcNow);
        _userRepository.GetByIdAsync(neverifikovan.Id, Arg.Any<CancellationToken>()).Returns(neverifikovan);

        var akcija = () => _sut.CreateAsync(Request(Ponedeljak), neverifikovan.Id, CancellationToken.None);

        await akcija.Should().ThrowAsync<EmailNotVerifiedException>();
    }

    [Fact]
    public async Task CreateAsync_odbija_neaktivan_paket()
    {
        var request = Request(Ponedeljak) with { PackageId = Guid.NewGuid() };

        var akcija = () => _sut.CreateAsync(request, _user.Id, CancellationToken.None);

        await akcija.Should().ThrowAsync<EntityNotFoundException>();
    }

    [Fact]
    public async Task CreateAsync_odbija_neaktivan_termin()
    {
        var neaktivan = TestFactory.CreateTimeSlot("Stari termin");
        neaktivan.Deactivate();
        _timeSlotRepository.GetByIdAsync(neaktivan.Id, Arg.Any<CancellationToken>()).Returns(neaktivan);

        var akcija = () => _sut.CreateAsync(Request(Ponedeljak) with { TimeSlotId = neaktivan.Id },
            _user.Id, CancellationToken.None);

        await akcija.Should().ThrowAsync<EntityNotFoundException>();
    }

    [Fact]
    public async Task CreateAsync_prevodi_sukob_transakcija_u_popunjen_kapacitet()
    {
        _transaction.CommitAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new ConcurrencyConflictException("sukob")));

        var akcija = () => _sut.CreateAsync(Request(Ponedeljak), _user.Id, CancellationToken.None);

        await akcija.Should().ThrowAsync<CapacityExceededException>();
    }

    [Fact]
    public async Task CancelByClientAsync_ne_dozvoljava_otkazivanje_tudje_rezervacije()
    {
        var reservation = TestFactory.CreateReservation(_clock.UtcNow, Subota, userId: Guid.NewGuid());
        _reservationRepository.GetByIdAsync(reservation.Id, Arg.Any<CancellationToken>()).Returns(reservation);

        var akcija = () => _sut.CancelByClientAsync(reservation.Id, _user.Id,
            "Dete se razbolelo pa odlazemo.", CancellationToken.None);

        await akcija.Should().ThrowAsync<ForbiddenException>();
        reservation.Status.Should().Be(ReservationStatus.PendingConfirmation);
    }

    [Fact]
    public async Task CancelByClientAsync_belezi_razlog_i_salje_obavestenje()
    {
        var reservation = TestFactory.CreateReservation(_clock.UtcNow, Subota, userId: _user.Id);
        _reservationRepository.GetByIdAsync(reservation.Id, Arg.Any<CancellationToken>()).Returns(reservation);

        await _sut.CancelByClientAsync(reservation.Id, _user.Id, "Dete se razbolelo pa odlazemo.", CancellationToken.None);

        reservation.Status.Should().Be(ReservationStatus.CancelledByClient);
        await _cancellationRepository.Received(1).AddAsync(
            Arg.Is<ReservationCancellation>(c => c.Reason == "Dete se razbolelo pa odlazemo." && c.CancelledByUserId == _user.Id),
            Arg.Any<CancellationToken>());
        await _outbox.Received(1).AddAsync(
            Arg.Is<OutboxMessage>(m => m.Type == OutboxMessageType.ReservationCancelled), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CancelByClientAsync_vraca_gresku_za_nepostojecu_rezervaciju()
    {
        var akcija = () => _sut.CancelByClientAsync(Guid.NewGuid(), _user.Id,
            "Dete se razbolelo pa odlazemo.", CancellationToken.None);

        await akcija.Should().ThrowAsync<EntityNotFoundException>();
    }

    [Fact]
    public async Task CancelByAdminAsync_belezi_administratora_kao_izvrsioca()
    {
        var adminId = Guid.NewGuid();
        var reservation = TestFactory.CreateReservation(_clock.UtcNow, Subota, userId: _user.Id);
        _reservationRepository.GetByIdAsync(reservation.Id, Arg.Any<CancellationToken>()).Returns(reservation);

        await _sut.CancelByAdminAsync(reservation.Id, adminId, null, CancellationToken.None);

        reservation.Status.Should().Be(ReservationStatus.CancelledByAdmin);
        await _cancellationRepository.Received(1).AddAsync(
            Arg.Is<ReservationCancellation>(c => c.CancelledByUserId == adminId), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CancelByAdminAsync_odbija_prekratak_razlog()
    {
        var reservation = TestFactory.CreateReservation(_clock.UtcNow, Subota, userId: _user.Id);
        _reservationRepository.GetByIdAsync(reservation.Id, Arg.Any<CancellationToken>()).Returns(reservation);

        var akcija = () => _sut.CancelByAdminAsync(reservation.Id, Guid.NewGuid(), "Test", CancellationToken.None);

        await akcija.Should().ThrowAsync<DomainValidationException>();
        reservation.Status.Should().Be(ReservationStatus.PendingConfirmation);
    }

    [Fact]
    public async Task CancelByAdminAsync_bez_razloga_upisuje_podrazumevani_razlog()
    {
        var reservation = TestFactory.CreateReservation(_clock.UtcNow, Subota, userId: _user.Id);
        _reservationRepository.GetByIdAsync(reservation.Id, Arg.Any<CancellationToken>()).Returns(reservation);

        await _sut.CancelByAdminAsync(reservation.Id, Guid.NewGuid(), "  ", CancellationToken.None);

        await _cancellationRepository.Received(1).AddAsync(
            Arg.Is<ReservationCancellation>(c => c.Reason.Length >= 10), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ConfirmArrivalAsync_potvrdjuje_rezervaciju_u_roku()
    {
        var reservation = TestFactory.CreateReservation(_clock.UtcNow, Subota, package: _package,
            userId: _user.Id, timeSlotId: _timeSlot.Id);
        _reservationRepository.GetByIdAsync(reservation.Id, Arg.Any<CancellationToken>()).Returns(reservation);
        _clock.Advance(TimeSpan.FromDays(2));

        var result = await _sut.ConfirmArrivalAsync(reservation.Id, Guid.NewGuid(), CancellationToken.None);

        result.Status.Should().Be(nameof(ReservationStatus.Confirmed));
        result.DaysUntilDeadline.Should().BeNull();
        await _outbox.Received(1).AddAsync(
            Arg.Is<OutboxMessage>(m => m.Type == OutboxMessageType.ReservationConfirmed), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetByIdAsync_ne_dozvoljava_klijentu_pregled_tudje_rezervacije()
    {
        var reservation = TestFactory.CreateReservation(_clock.UtcNow, Subota, userId: Guid.NewGuid());
        _reservationRepository.GetByIdAsync(reservation.Id, Arg.Any<CancellationToken>()).Returns(reservation);

        var akcija = () => _sut.GetByIdAsync(reservation.Id, _user.Id, isAdmin: false, CancellationToken.None);

        await akcija.Should().ThrowAsync<ForbiddenException>();
    }

    [Fact]
    public async Task GetByIdAsync_dozvoljava_administratoru_pregled_svake_rezervacije()
    {
        var reservation = TestFactory.CreateReservation(_clock.UtcNow, Subota, package: _package,
            userId: Guid.NewGuid(), timeSlotId: _timeSlot.Id);
        _reservationRepository.GetByIdAsync(reservation.Id, Arg.Any<CancellationToken>()).Returns(reservation);

        var result = await _sut.GetByIdAsync(reservation.Id, Guid.NewGuid(), isAdmin: true, CancellationToken.None);

        result.Id.Should().Be(reservation.Id);
        result.PackageName.Should().Be(_package.Name);
        result.TimeSlotName.Should().Be(_timeSlot.Name);
    }

    // T-11 i T-13 na nivou servisa: posao ponistava samo istekle, a ponovno pokretanje nema dejstva
    [Fact]
    public async Task ExpireOverdueReservationsAsync_ponistava_istekle_i_salje_obavestenje()
    {
        var reservation = TestFactory.CreateReservation(_clock.UtcNow, Subota, userId: _user.Id);
        _clock.Advance(TimeSpan.FromDays(6));
        _reservationRepository.GetDueForExpirationAsync(Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns([reservation]);

        var prvi = await _sut.ExpireOverdueReservationsAsync(CancellationToken.None);
        var drugi = await _sut.ExpireOverdueReservationsAsync(CancellationToken.None);

        prvi.Should().Be(1);
        drugi.Should().Be(0);
        reservation.Status.Should().Be(ReservationStatus.AutoExpired);
        await _outbox.Received(1).AddAsync(
            Arg.Is<OutboxMessage>(m => m.Type == OutboxMessageType.ReservationAutoExpired), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CompleteOverdueReservationsAsync_oznacava_odrzane_proslave()
    {
        var reservation = TestFactory.CreateReservation(_clock.UtcNow, Subota, userId: _user.Id);
        reservation.ConfirmArrival(_clock.UtcNow.AddDays(1));
        _clock.Advance(TimeSpan.FromDays(60));
        _reservationRepository.GetDueForCompletionAsync(Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns([reservation]);

        var count = await _sut.CompleteOverdueReservationsAsync(CancellationToken.None);

        count.Should().Be(1);
        reservation.Status.Should().Be(ReservationStatus.Completed);
    }

    [Theory]
    [InlineData(0, 0, 1, 20)]
    [InlineData(-5, 500, 1, 100)]
    [InlineData(3, 10, 3, 10)]
    public async Task GetByUserAsync_ogranicava_stranu_i_velicinu_strane(
        int page, int pageSize, int expectedPage, int expectedPageSize)
    {
        _reservationRepository.GetByUserAsync(_user.Id, Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(new PagedResult<Reservation>([], 0, expectedPage, expectedPageSize));

        await _sut.GetByUserAsync(_user.Id, page, pageSize, CancellationToken.None);

        await _reservationRepository.Received(1)
            .GetByUserAsync(_user.Id, expectedPage, expectedPageSize, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetFilteredAsync_prosledjuje_filtere_repozitorijumu()
    {
        var korisnik = Guid.NewGuid();
        var query = new AdminReservationFilterQuery("confirmed", Ponedeljak, Subota, korisnik, 1, 10);
        _reservationRepository.GetFilteredAsync(Arg.Any<ReservationFilter>(), Arg.Any<CancellationToken>())
            .Returns(new PagedResult<Reservation>([], 0, 1, 10));

        await _sut.GetFilteredAsync(query, CancellationToken.None);

        await _reservationRepository.Received(1).GetFilteredAsync(
            new ReservationFilter(ReservationStatus.Confirmed, Ponedeljak, Subota, korisnik, 1, 10),
            Arg.Any<CancellationToken>());
    }
}
