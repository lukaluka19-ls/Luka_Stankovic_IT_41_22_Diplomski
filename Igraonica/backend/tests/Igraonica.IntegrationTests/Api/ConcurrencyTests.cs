using System.Net;
using FluentAssertions;
using Igraonica.Infrastructure.Persistence;
using Igraonica.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Igraonica.IntegrationTests.Api;

public class ConcurrencyTests(ApiFactory factory) : ApiTestBase(factory)
{
    // T-18
    [Fact]
    public async Task Od_deset_istovremenih_zahteva_za_isti_radni_dan_uspeva_tacno_jedan()
    {
        var clients = new List<HttpClient>();
        for (var i = 0; i < 10; i++)
            clients.Add(await NewParentAsync($"istovremeni{i}@example.com"));

        var date = NextMonday();
        var responses = await Task.WhenAll(clients.Select(c => CreateReservationAsync(c, date)));

        responses.Count(r => r.StatusCode == HttpStatusCode.Created).Should().Be(1);
        responses.Where(r => r.StatusCode != HttpStatusCode.Created)
            .Should().OnlyContain(r => r.StatusCode == HttpStatusCode.Conflict);

        var saved = await Factory.WithScopeAsync(sp =>
            sp.GetRequiredService<ApplicationDbContext>().Reservations.CountAsync(r => r.EventDate == date));
        saved.Should().Be(1);
    }

    [Fact]
    public async Task Istovremeni_zahtevi_za_isti_termin_vikendom_daju_jednu_rezervaciju()
    {
        var clients = new List<HttpClient>();
        for (var i = 0; i < 5; i++)
            clients.Add(await NewParentAsync($"vikend{i}@example.com"));

        var (_, timeSlots) = await CatalogAsync();
        var date = NextSaturday();
        var responses = await Task.WhenAll(clients.Select(c => CreateReservationAsync(c, date, timeSlots[0].Id)));

        responses.Count(r => r.StatusCode == HttpStatusCode.Created).Should().Be(1);
        responses.Where(r => r.StatusCode != HttpStatusCode.Created)
            .Should().OnlyContain(r => r.StatusCode == HttpStatusCode.Conflict);
    }
}
