using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Igraonica.Application.DTOs;
using Igraonica.Domain.Entities;
using Igraonica.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Igraonica.IntegrationTests.Infrastructure;

[Collection(ApiCollection.Name)]
public abstract class ApiTestBase : IAsyncLifetime
{
    protected const string AdminEmail = "admin@joyland.local";
    protected const string AdminPassword = "Administrator123!";
    protected const string ParentEmail = "roditelj@example.com";
    protected const string ParentPassword = "Roditelj123!";
    protected const string Reason = "Dete se razbolelo pa odlazemo proslavu.";

    protected readonly ApiFactory Factory;

    protected ApiTestBase(ApiFactory factory)
    {
        Factory = factory;
    }

    public Task InitializeAsync() => Factory.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    protected HttpClient Anonymous() => Factory.CreateClient();

    protected async Task<HttpClient> LoginAsync(string email, string password)
    {
        var client = Factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, password));
        response.EnsureSuccessStatusCode();

        var tokens = await response.Content.ReadFromJsonAsync<TokenResponseDto>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens!.AccessToken);
        return client;
    }

    protected Task<HttpClient> AdminAsync() => LoginAsync(AdminEmail, AdminPassword);

    protected Task<HttpClient> ParentAsync() => LoginAsync(ParentEmail, ParentPassword);

    // Registruje novog roditelja i potvrdjuje mu adresu tokenom iz baze.
    protected async Task<HttpClient> NewParentAsync(string email, bool verify = true)
    {
        var register = await Anonymous().PostAsJsonAsync("/api/auth/register",
            new RegisterRequest(email, "Lozinka123!", "Petar", "Petrovic", "0651234567"));
        register.EnsureSuccessStatusCode();

        if (verify)
        {
            var token = await GetUserAsync(email, u => u.EmailVerificationToken);
            var response = await Anonymous().PostAsJsonAsync("/api/auth/verify-email", new VerifyEmailRequest(token!));
            response.EnsureSuccessStatusCode();
        }

        return await LoginAsync(email, "Lozinka123!");
    }

    protected Task<T> GetUserAsync<T>(string email, Func<User, T> selector) =>
        Factory.WithScopeAsync(async sp =>
        {
            var db = sp.GetRequiredService<ApplicationDbContext>();
            var user = await db.Users.AsNoTracking().SingleAsync(u => u.Email == email);
            return selector(user);
        });

    protected async Task<(PackageDto Package, IReadOnlyList<TimeSlotDto> TimeSlots)> CatalogAsync()
    {
        var client = Anonymous();
        var packages = await client.GetFromJsonAsync<List<PackageDto>>("/api/packages");
        var timeSlots = await client.GetFromJsonAsync<List<TimeSlotDto>>("/api/timeslots");
        return (packages!.First(p => p.Name == "Osnovni paket"), timeSlots!.OrderBy(t => t.StartTime).ToList());
    }

    protected static DateOnly NextDay(DateOnly from, DayOfWeek day, int minDaysAhead = 30)
    {
        var date = from.AddDays(minDaysAhead);
        while (date.DayOfWeek != day)
            date = date.AddDays(1);
        return date;
    }

    protected DateOnly NextMonday() => NextDay(Factory.Clock.Today, DayOfWeek.Monday);

    protected DateOnly NextSaturday() => NextDay(Factory.Clock.Today, DayOfWeek.Saturday);

    protected async Task<HttpResponseMessage> CreateReservationAsync(
        HttpClient client, DateOnly date, Guid? timeSlotId = null, int children = 10)
    {
        var (package, timeSlots) = await CatalogAsync();
        var request = new CreateReservationRequest("Marko", 6, date, timeSlotId ?? timeSlots[0].Id, children, package.Id);
        return await client.PostAsJsonAsync("/api/reservations", request);
    }

    protected async Task<ReservationDto> CreateReservationOkAsync(
        HttpClient client, DateOnly date, Guid? timeSlotId = null, int children = 10)
    {
        var response = await CreateReservationAsync(client, date, timeSlotId, children);
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<ReservationDto>())!;
    }

    protected static Task<HttpResponseMessage> CancelAsync(HttpClient client, Guid id, string? reason = Reason) =>
        client.PostAsJsonAsync($"/api/reservations/{id}/cancel", new { reason });

    protected static async Task<ProblemResponse> ProblemAsync(HttpResponseMessage response)
    {
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");
        var json = await response.Content.ReadAsStringAsync();
        return JsonSerializer.Deserialize<ProblemResponse>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
    }
}

public sealed record ProblemResponse(int Status, string? Title, string? Detail, string? ErrorCode);
