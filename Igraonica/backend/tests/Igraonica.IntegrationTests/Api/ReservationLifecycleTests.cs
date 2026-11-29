using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Igraonica.Application.DTOs;
using Igraonica.Application.Services;
using Igraonica.Domain.Enums;
using Igraonica.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Igraonica.IntegrationTests.Api;

public class ReservationLifecycleTests(ApiFactory factory) : ApiTestBase(factory)
{
    // Pomera sat tako da do proslave ostane tacno zadati broj dana.
    private void MoveClockTo(DateOnly eventDate, int daysBefore) =>
        Factory.Clock.Advance(TimeSpan.FromDays(eventDate.DayNumber - Factory.Clock.Today.DayNumber - daysBefore));

    private async Task<ReservationDto> GetAsync(HttpClient client, Guid id) =>
        (await client.GetFromJsonAsync<ReservationDto>($"/api/reservations/{id}"))!;

    // T-05
    [Fact]
    public async Task Otkazivanje_sesnaest_dana_pre_proslave_uspeva()
    {
        var client = await ParentAsync();
        var reservation = await CreateReservationOkAsync(client, NextMonday());
        MoveClockTo(reservation.EventDate, 16);

        var response = await CancelAsync(client, reservation.Id);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await GetAsync(client, reservation.Id)).Status.Should().Be(nameof(ReservationStatus.CancelledByClient));
    }

    // T-06
    [Fact]
    public async Task Otkazivanje_tacno_petnaest_dana_pre_proslave_uspeva()
    {
        var client = await ParentAsync();
        var reservation = await CreateReservationOkAsync(client, NextMonday());
        MoveClockTo(reservation.EventDate, 15);

        var response = await CancelAsync(client, reservation.Id);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    // T-07
    [Fact]
    public async Task Otkazivanje_cetrnaest_dana_pre_proslave_se_odbija()
    {
        var client = await ParentAsync();
        var reservation = await CreateReservationOkAsync(client, NextMonday());
        MoveClockTo(reservation.EventDate, 14);

        var response = await CancelAsync(client, reservation.Id);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ProblemAsync(response)).ErrorCode.Should().Be("CANCELLATION_DEADLINE_PASSED");
    }

    // T-08 i T-09
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Kratko")]
    public async Task Otkazivanje_bez_razloga_ili_sa_kratkim_razlogom_se_odbija(string? reason)
    {
        var client = await ParentAsync();
        var reservation = await CreateReservationOkAsync(client, NextMonday());

        var response = await CancelAsync(client, reservation.Id, reason);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ProblemAsync(response)).ErrorCode.Should().Be("VALIDATION_FAILED");
        (await GetAsync(client, reservation.Id)).Status.Should().Be(nameof(ReservationStatus.PendingConfirmation));
    }

    // T-11, T-12 i T-13
    [Fact]
    public async Task Pozadinski_posao_ponistava_samo_rezervacije_kojima_je_istekao_rok()
    {
        var client = await ParentAsync();
        var (_, timeSlots) = await CatalogAsync();
        var date = NextSaturday();
        var stara = await CreateReservationOkAsync(client, date, timeSlots[0].Id);

        Factory.Clock.Advance(TimeSpan.FromDays(2));
        var nova = await CreateReservationOkAsync(client, date, timeSlots[1].Id);

        // stara ima 6 dana, nova 4 dana
        Factory.Clock.Advance(TimeSpan.FromDays(4));

        var expired = await Factory.WithScopeAsync(sp =>
            sp.GetRequiredService<IReservationService>().ExpireOverdueReservationsAsync(CancellationToken.None));
        var expiredAgain = await Factory.WithScopeAsync(sp =>
            sp.GetRequiredService<IReservationService>().ExpireOverdueReservationsAsync(CancellationToken.None));

        expired.Should().Be(1);
        expiredAgain.Should().Be(0);
        (await GetAsync(client, stara.Id)).Status.Should().Be(nameof(ReservationStatus.AutoExpired));
        (await GetAsync(client, nova.Id)).Status.Should().Be(nameof(ReservationStatus.PendingConfirmation));
    }

    [Fact]
    public async Task Istekla_rezervacija_oslobadja_dan()
    {
        var client = await ParentAsync();
        var date = NextMonday();
        await CreateReservationOkAsync(client, date);
        Factory.Clock.Advance(TimeSpan.FromDays(6));
        await Factory.WithScopeAsync(sp =>
            sp.GetRequiredService<IReservationService>().ExpireOverdueReservationsAsync(CancellationToken.None));

        var again = await CreateReservationAsync(await NewParentAsync("posle.isteka@example.com"), date);

        again.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    // T-15
    [Fact]
    public async Task Administrator_ne_moze_da_potvrdi_rezervaciju_posle_roka()
    {
        var reservation = await CreateReservationOkAsync(await ParentAsync(), NextMonday());
        Factory.Clock.Advance(TimeSpan.FromDays(6));

        var response = await (await AdminAsync()).PostAsync($"/api/admin/reservations/{reservation.Id}/confirm", null);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ProblemAsync(response)).ErrorCode.Should().Be("CONFIRMATION_DEADLINE_PASSED");
    }

    [Fact]
    public async Task Administrator_potvrdjuje_dolazak_u_roku()
    {
        var reservation = await CreateReservationOkAsync(await ParentAsync(), NextMonday());
        Factory.Clock.Advance(TimeSpan.FromDays(3));

        var response = await (await AdminAsync()).PostAsync($"/api/admin/reservations/{reservation.Id}/confirm", null);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var confirmed = await response.Content.ReadFromJsonAsync<ReservationDto>();
        confirmed!.Status.Should().Be(nameof(ReservationStatus.Confirmed));
        confirmed.ConfirmedAt.Should().NotBeNull();
    }

    // T-16
    [Fact]
    public async Task Otkazivanje_vec_otkazane_rezervacije_vraca_konflikt()
    {
        var client = await ParentAsync();
        var reservation = await CreateReservationOkAsync(client, NextMonday());
        await CancelAsync(client, reservation.Id);

        var response = await CancelAsync(client, reservation.Id);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ProblemAsync(response)).ErrorCode.Should().Be("INVALID_STATE_TRANSITION");
    }

    // T-17
    [Fact]
    public async Task Otkazana_rezervacija_oslobadja_termin()
    {
        var client = await ParentAsync();
        var date = NextMonday();
        var reservation = await CreateReservationOkAsync(client, date);
        await CancelAsync(client, reservation.Id);

        var second = await CreateReservationAsync(client, date);

        second.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Klijent_moze_da_otkaze_potvrdjenu_rezervaciju()
    {
        var client = await ParentAsync();
        var reservation = await CreateReservationOkAsync(client, NextMonday());
        await (await AdminAsync()).PostAsync($"/api/admin/reservations/{reservation.Id}/confirm", null);

        var response = await CancelAsync(client, reservation.Id);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Administrator_otkazuje_rezervaciju_i_posle_roka_za_klijenta()
    {
        var client = await ParentAsync();
        var reservation = await CreateReservationOkAsync(client, NextMonday());
        MoveClockTo(reservation.EventDate, 3);

        var response = await (await AdminAsync()).DeleteAsync(
            $"/api/admin/reservations/{reservation.Id}?reason=Igraonica%20zatvorena%20zbog%20radova");

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await GetAsync(client, reservation.Id)).Status.Should().Be(nameof(ReservationStatus.CancelledByAdmin));
    }
}
