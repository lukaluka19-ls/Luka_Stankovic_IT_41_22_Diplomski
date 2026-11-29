using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Igraonica.Application.DTOs;
using Igraonica.Domain.Enums;
using Igraonica.Infrastructure.Persistence;
using Igraonica.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Igraonica.IntegrationTests.Api;

public class ReservationCreationTests(ApiFactory factory) : ApiTestBase(factory)
{
    // T-01
    [Fact]
    public async Task Prva_rezervacija_za_radni_dan_uspeva()
    {
        var client = await ParentAsync();

        var reservation = await CreateReservationOkAsync(client, NextMonday());

        reservation.Status.Should().Be(nameof(ReservationStatus.PendingConfirmation));
        reservation.ReservationNumber.Should().MatchRegex(@"^REZ-\d{4}-\d{5}$");
        reservation.DaysUntilDeadline.Should().Be(5);
    }

    // T-02
    [Fact]
    public async Task Druga_rezervacija_za_isti_radni_dan_se_odbija()
    {
        var date = NextMonday();
        var (_, timeSlots) = await CatalogAsync();
        await CreateReservationOkAsync(await ParentAsync(), date, timeSlots[0].Id);

        var response = await CreateReservationAsync(await NewParentAsync("drugi@example.com"), date, timeSlots[1].Id);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ProblemAsync(response)).ErrorCode.Should().Be("CAPACITY_EXCEEDED");
    }

    // T-03 i T-04
    [Fact]
    public async Task Subota_prima_tri_rezervacije_a_cetvrta_se_odbija()
    {
        var date = NextSaturday();
        var (_, timeSlots) = await CatalogAsync();
        var client = await ParentAsync();

        foreach (var slot in timeSlots.Take(3))
            await CreateReservationOkAsync(client, date, slot.Id);

        var fourth = await CreateReservationAsync(await NewParentAsync("cetvrti@example.com"), date, timeSlots[0].Id);

        fourth.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ProblemAsync(fourth)).ErrorCode.Should().Be("CAPACITY_EXCEEDED");
    }

    [Fact]
    public async Task Isti_termin_vikendom_ne_moze_biti_rezervisan_dva_puta()
    {
        var date = NextSaturday();
        var (_, timeSlots) = await CatalogAsync();
        await CreateReservationOkAsync(await ParentAsync(), date, timeSlots[0].Id);

        var response = await CreateReservationAsync(await NewParentAsync("isti.termin@example.com"), date, timeSlots[0].Id);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ProblemAsync(response)).ErrorCode.Should().Be("TIME_SLOT_UNAVAILABLE");
    }

    // T-10
    [Fact]
    public async Task Korisnik_koji_nije_potvrdio_adresu_ne_moze_da_rezervise()
    {
        var client = await NewParentAsync("nepotvrdjen@example.com", verify: false);

        var response = await CreateReservationAsync(client, NextMonday());

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await ProblemAsync(response)).ErrorCode.Should().Be("EMAIL_NOT_VERIFIED");
    }

    // T-14
    [Fact]
    public async Task Cena_se_racuna_iz_cenovnika_paketa()
    {
        var (package, _) = await CatalogAsync();

        var reservation = await CreateReservationOkAsync(await ParentAsync(), NextMonday(), children: 12);

        reservation.TotalPrice.Should().Be(package.BasePrice + package.PricePerChild * 12);
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(15, 10)]
    [InlineData(6, 0)]
    [InlineData(6, 41)]
    public async Task Neispravan_zahtev_vraca_400_sa_porukom_na_srpskom(int age, int children)
    {
        var (package, timeSlots) = await CatalogAsync();
        var client = await ParentAsync();

        var response = await client.PostAsJsonAsync("/api/reservations",
            new CreateReservationRequest("Marko", age, NextMonday(), timeSlots[0].Id, children, package.Id));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await ProblemAsync(response);
        problem.ErrorCode.Should().Be("VALIDATION_FAILED");
        problem.Detail.Should().MatchRegex("(Uzrast|Broj dece)");
    }

    [Fact]
    public async Task Datum_u_proslosti_se_odbija()
    {
        var response = await CreateReservationAsync(await ParentAsync(), Factory.Clock.Today.AddDays(-1));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ProblemAsync(response)).ErrorCode.Should().Be("VALIDATION_FAILED");
    }

    [Fact]
    public async Task Nepostojeci_paket_vraca_404()
    {
        var (_, timeSlots) = await CatalogAsync();
        var client = await ParentAsync();

        var response = await client.PostAsJsonAsync("/api/reservations",
            new CreateReservationRequest("Marko", 6, NextMonday(), timeSlots[0].Id, 10, Guid.NewGuid()));

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Kreiranje_upisuje_obavestenje_i_zapis_u_evidenciju()
    {
        var reservation = await CreateReservationOkAsync(await ParentAsync(), NextMonday());

        var (outbox, audit) = await Factory.WithScopeAsync(async sp =>
        {
            var db = sp.GetRequiredService<ApplicationDbContext>();
            return (await db.OutboxMessages.CountAsync(m => m.Type == OutboxMessageType.ReservationCreated),
                await db.AuditLogs.CountAsync(a => a.Action == "CreateReservation"));
        });

        outbox.Should().Be(1);
        audit.Should().Be(1);
        reservation.Id.Should().NotBeEmpty();
    }

    [Fact]
    public async Task Brojevi_rezervacija_su_jedinstveni_i_rastu()
    {
        var client = await ParentAsync();
        var (_, timeSlots) = await CatalogAsync();
        var date = NextSaturday();

        var first = await CreateReservationOkAsync(client, date, timeSlots[0].Id);
        var second = await CreateReservationOkAsync(client, date, timeSlots[1].Id);

        string.CompareOrdinal(second.ReservationNumber, first.ReservationNumber).Should().BePositive();
    }

    [Fact]
    public async Task Dostupnost_prikazuje_zauzete_termine()
    {
        var date = NextSaturday();
        var (_, timeSlots) = await CatalogAsync();
        await CreateReservationOkAsync(await ParentAsync(), date, timeSlots[1].Id);

        var days = await Anonymous().GetFromJsonAsync<List<AvailabilityDayDto>>(
            $"/api/availability?from={date:yyyy-MM-dd}&to={date:yyyy-MM-dd}");

        var day = days!.Single();
        day.Capacity.Should().Be(3);
        day.Remaining.Should().Be(2);
        day.BookedTimeSlotIds.Should().Equal(timeSlots[1].Id);
    }
}
