using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Igraonica.Application.DTOs;
using Igraonica.Domain.Entities;
using Igraonica.Domain.Enums;
using Igraonica.Infrastructure.BackgroundJobs;
using Igraonica.Infrastructure.Persistence;
using Igraonica.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Igraonica.IntegrationTests.Api;

public class NonFunctionalRequirementsTests(ApiFactory factory) : ApiTestBase(factory)
{
    [Fact]
    public async Task Neuspeh_slanja_poste_ne_ponistava_rezervaciju_a_poruka_se_salje_kasnije()
    {
        var reservation = await CreateReservationOkAsync(await ParentAsync(), NextMonday());
        var processor = new OutboxProcessorService(
            Factory.Services.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<OutboxProcessorService>.Instance);

        Factory.Email.ShouldFail = true;
        await processor.ProcessBatchAsync(CancellationToken.None);

        var afterFailure = (await ReadOutboxAsync()).Single(m => m.Type == OutboxMessageType.ReservationCreated);
        afterFailure.SentAt.Should().BeNull();
        afterFailure.RetryCount.Should().Be(1);

        var mine = await (await ParentAsync()).GetFromJsonAsync<PagedResultDto<ReservationDto>>("/api/reservations/my");
        mine!.Items.Should().ContainSingle(r => r.Id == reservation.Id && r.Status == "PendingConfirmation");

        Factory.Email.ShouldFail = false;
        await processor.ProcessBatchAsync(CancellationToken.None);

        (await ReadOutboxAsync()).Single(m => m.Id == afterFailure.Id).SentAt.Should().NotBeNull();
        Factory.Email.SentTo.Should().Contain(ParentEmail);
    }

    [Fact]
    public async Task Sesti_pokusaj_prijave_u_istom_minutu_se_odbija()
    {
        await using var limited = Factory.WithWebHostBuilder(b => b.UseSetting("RateLimit:LoginAttemptsPerMinute", "5"));
        var client = limited.CreateClient();
        var request = new LoginRequest(ParentEmail, "PogresnaLozinka1!");

        for (var i = 0; i < 5; i++)
            (await client.PostAsJsonAsync("/api/auth/login", request)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var sixth = await client.PostAsJsonAsync("/api/auth/login", request);

        sixth.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task Operacije_citanja_pri_50_istovremenih_korisnika_traju_manje_od_500_ms()
    {
        var client = Anonymous();
        var from = Factory.Clock.Today.AddDays(1);
        var urls = new[]
        {
            "/api/packages",
            "/api/timeslots",
            $"/api/availability?from={from:yyyy-MM-dd}&to={from.AddDays(30):yyyy-MM-dd}",
        };
        foreach (var url in urls)
            (await client.GetAsync(url)).EnsureSuccessStatusCode();

        var durations = await Task.WhenAll(Enumerable.Range(0, 50).Select(async i =>
        {
            var watch = Stopwatch.StartNew();
            var response = await client.GetAsync(urls[i % urls.Length]);
            watch.Stop();
            response.EnsureSuccessStatusCode();
            return watch.ElapsedMilliseconds;
        }));

        var p95 = durations.Order().ElementAt((int)Math.Ceiling(durations.Length * 0.95) - 1);
        p95.Should().BeLessThan(500);
    }

    [Fact]
    public async Task Kreiranje_rezervacije_traje_manje_od_jedne_sekunde()
    {
        var parent = await ParentAsync();
        await CreateReservationOkAsync(parent, NextMonday());

        var watch = Stopwatch.StartNew();
        await CreateReservationOkAsync(parent, NextMonday().AddDays(7));
        watch.Stop();

        watch.ElapsedMilliseconds.Should().BeLessThan(1000);
    }

    [Fact]
    public async Task OpenApi_dokument_se_generise_automatski_i_opisuje_krajnje_tacke()
    {
        var json = await Anonymous().GetStringAsync("/openapi/v1.json");

        json.Should().Contain("\"openapi\"")
            .And.Contain("/api/reservations")
            .And.Contain("/api/admin/reservations")
            .And.Contain("/api/availability")
            .And.Contain("/api/auth/login");
    }

    private Task<List<OutboxMessage>> ReadOutboxAsync() =>
        Factory.WithScopeAsync(sp =>
            sp.GetRequiredService<ApplicationDbContext>().OutboxMessages.AsNoTracking().ToListAsync());
}
