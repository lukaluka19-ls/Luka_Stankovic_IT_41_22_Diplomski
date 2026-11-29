using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Igraonica.Application.DTOs;
using Igraonica.Domain.Enums;
using Igraonica.IntegrationTests.Infrastructure;

namespace Igraonica.IntegrationTests.Api;

public class AdminTests(ApiFactory factory) : ApiTestBase(factory)
{
    [Fact]
    public async Task Filtriranje_po_stanju_datumu_i_korisniku()
    {
        var parent = await ParentAsync();
        var monday = NextMonday();
        var later = monday.AddDays(7);
        var first = await CreateReservationOkAsync(parent, monday);
        await CreateReservationOkAsync(parent, later);
        var admin = await AdminAsync();
        await admin.PostAsync($"/api/admin/reservations/{first.Id}/confirm", null);

        var byStatus = await admin.GetFromJsonAsync<PagedResultDto<ReservationDto>>(
            "/api/admin/reservations?status=Confirmed");
        var byDate = await admin.GetFromJsonAsync<PagedResultDto<ReservationDto>>(
            $"/api/admin/reservations?fromDate={later:yyyy-MM-dd}&toDate={later:yyyy-MM-dd}");
        var byUser = await admin.GetFromJsonAsync<PagedResultDto<ReservationDto>>(
            $"/api/admin/reservations?userId={first.UserId}");

        byStatus!.Items.Should().ContainSingle(r => r.Id == first.Id);
        byDate!.Items.Should().ContainSingle(r => r.EventDate == later);
        byUser!.TotalCount.Should().Be(2);
    }

    [Fact]
    public async Task Velicina_strane_je_ogranicena_na_sto()
    {
        var admin = await AdminAsync();

        var page = await admin.GetFromJsonAsync<PagedResultDto<ReservationDto>>(
            "/api/admin/reservations?page=0&pageSize=500");

        page!.Page.Should().Be(1);
        page.PageSize.Should().Be(100);
    }

    [Fact]
    public async Task Statistika_broji_rezervacije_i_prihod_od_potvrdjenih()
    {
        var parent = await ParentAsync();
        var (_, timeSlots) = await CatalogAsync();
        var saturday = NextSaturday();
        var confirmed = await CreateReservationOkAsync(parent, saturday, timeSlots[0].Id);
        await CreateReservationOkAsync(parent, saturday, timeSlots[1].Id);
        var admin = await AdminAsync();
        await admin.PostAsync($"/api/admin/reservations/{confirmed.Id}/confirm", null);

        var stats = await admin.GetFromJsonAsync<StatisticsDto>("/api/admin/statistics");

        stats!.TotalReservations.Should().Be(2);
        stats.Confirmed.Should().Be(1);
        stats.PendingConfirmation.Should().Be(1);
        stats.TotalRevenue.Should().Be(confirmed.TotalPrice);
    }

    [Fact]
    public async Task Evidencija_aktivnosti_belezi_ko_je_izvrsio_akciju()
    {
        var reservation = await CreateReservationOkAsync(await ParentAsync(), NextMonday());
        var admin = await AdminAsync();
        var cancel = await admin.DeleteAsync(
            $"/api/admin/reservations/{reservation.Id}?reason=Igraonica%20je%20zatvorena%20tog%20dana");
        cancel.StatusCode.Should().Be(HttpStatusCode.NoContent, await cancel.Content.ReadAsStringAsync());
        var adminId = await GetUserAsync(AdminEmail, u => u.Id);

        var logs = await admin.GetFromJsonAsync<PagedResultDto<AuditLogDto>>("/api/admin/audit-logs");

        logs!.Items.Should().Contain(l => l.UserId == reservation.UserId && l.Action == "CreateReservation");
        logs.Items.Should().Contain(l => l.UserId == adminId && l.Action != "CreateReservation");
    }

    [Fact]
    public async Task Administrator_menja_cenu_paketa_bez_uticaja_na_postojece_rezervacije()
    {
        var reservation = await CreateReservationOkAsync(await ParentAsync(), NextMonday());
        var (package, _) = await CatalogAsync();
        var admin = await AdminAsync();

        var update = await admin.PutAsJsonAsync($"/api/admin/packages/{package.Id}",
            new UpdatePackageRequest(package.Name, package.Description, package.BasePrice + 1000, package.PricePerChild, true));
        update.StatusCode.Should().Be(HttpStatusCode.OK);

        var after = await admin.GetFromJsonAsync<PagedResultDto<ReservationDto>>("/api/admin/reservations");
        after!.Items.Single(r => r.Id == reservation.Id).TotalPrice.Should().Be(reservation.TotalPrice);

        await admin.PutAsJsonAsync($"/api/admin/packages/{package.Id}",
            new UpdatePackageRequest(package.Name, package.Description, package.BasePrice, package.PricePerChild, true));
    }

    [Fact]
    public async Task Moje_rezervacije_vraca_samo_rezervacije_prijavljenog_korisnika()
    {
        var parent = await ParentAsync();
        var other = await NewParentAsync("drugi.roditelj@example.com");
        var (_, timeSlots) = await CatalogAsync();
        var saturday = NextSaturday();
        await CreateReservationOkAsync(parent, saturday, timeSlots[0].Id);
        await CreateReservationOkAsync(other, saturday, timeSlots[1].Id);

        var mine = await parent.GetFromJsonAsync<PagedResultDto<ReservationDto>>("/api/reservations/my");

        mine!.TotalCount.Should().Be(1);
        mine.Items.Single().Status.Should().Be(nameof(ReservationStatus.PendingConfirmation));
    }

    [Fact]
    public async Task Iskljucen_termin_se_ne_nudi_i_ne_moze_se_rezervisati()
    {
        var (_, timeSlots) = await CatalogAsync();
        var slot = timeSlots[2];
        var admin = await AdminAsync();

        var off = await admin.PutAsJsonAsync($"/api/admin/timeslots/{slot.Id}/active", new SetTimeSlotActiveRequest(false));
        off.StatusCode.Should().Be(HttpStatusCode.OK);

        var publicSlots = await Anonymous().GetFromJsonAsync<List<TimeSlotDto>>("/api/timeslots");
        publicSlots!.Should().NotContain(t => t.Id == slot.Id);

        var response = await CreateReservationAsync(await ParentAsync(), NextSaturday(), slot.Id);
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        await admin.PutAsJsonAsync($"/api/admin/timeslots/{slot.Id}/active", new SetTimeSlotActiveRequest(true));
    }

    [Fact]
    public async Task Prekratak_razlog_administratora_vraca_400_a_rezervacija_ostaje_aktivna()
    {
        var reservation = await CreateReservationOkAsync(await ParentAsync(), NextMonday());
        var admin = await AdminAsync();

        var response = await admin.DeleteAsync($"/api/admin/reservations/{reservation.Id}?reason=Test");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ProblemAsync(response)).ErrorCode.Should().Be("VALIDATION_FAILED");

        var after = await admin.GetFromJsonAsync<PagedResultDto<ReservationDto>>("/api/admin/reservations");
        after!.Items.Single(r => r.Id == reservation.Id).Status.Should().Be(nameof(ReservationStatus.PendingConfirmation));
    }

    [Fact]
    public async Task Administrator_moze_da_otkaze_bez_razloga()
    {
        var reservation = await CreateReservationOkAsync(await ParentAsync(), NextMonday());

        var response = await (await AdminAsync()).DeleteAsync($"/api/admin/reservations/{reservation.Id}");

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Administrator_dodaje_termin_koji_se_odmah_nudi_klijentima()
    {
        var admin = await AdminAsync();

        var response = await admin.PostAsJsonAsync("/api/admin/timeslots",
            new CreateTimeSlotRequest(new TimeOnly(19, 0), new TimeOnly(21, 0), "Vecernji termin"));

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var created = await response.Content.ReadFromJsonAsync<TimeSlotDto>();
        var offered = await Anonymous().GetFromJsonAsync<List<TimeSlotDto>>("/api/timeslots");
        offered!.Should().Contain(t => t.Id == created!.Id && t.Name == "Vecernji termin");

        // termin se iskljucuje da ne bi uticao na ostale testove
        await admin.PutAsJsonAsync($"/api/admin/timeslots/{created!.Id}/active", new SetTimeSlotActiveRequest(false));
    }
}
