using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Igraonica.Application.DTOs;
using Igraonica.IntegrationTests.Infrastructure;

namespace Igraonica.IntegrationTests.Api;

public class AuthAndAccessTests(ApiFactory factory) : ApiTestBase(factory)
{
    [Fact]
    public async Task Registracija_potvrda_adrese_i_prijava()
    {
        var register = await Anonymous().PostAsJsonAsync("/api/auth/register",
            new RegisterRequest("nov.korisnik@example.com", "Lozinka123!", "Jovan", "Jovic", "0601234567"));
        register.StatusCode.Should().Be(HttpStatusCode.Created);

        var token = await GetUserAsync("nov.korisnik@example.com", u => u.EmailVerificationToken);
        var verify = await Anonymous().PostAsJsonAsync("/api/auth/verify-email", new VerifyEmailRequest(token!));
        verify.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var login = await Anonymous().PostAsJsonAsync("/api/auth/login",
            new LoginRequest("nov.korisnik@example.com", "Lozinka123!"));
        login.StatusCode.Should().Be(HttpStatusCode.OK);
        var tokens = await login.Content.ReadFromJsonAsync<TokenResponseDto>();
        tokens!.User.IsEmailVerified.Should().BeTrue();
        tokens.User.Role.Should().Be("Client");
    }

    [Fact]
    public async Task Registracija_sa_postojecom_adresom_vraca_konflikt()
    {
        var response = await Anonymous().PostAsJsonAsync("/api/auth/register",
            new RegisterRequest(ParentEmail, "Lozinka123!", "Ana", "Anic", "0601234567"));

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ProblemAsync(response)).ErrorCode.Should().Be("DUPLICATE_EMAIL");
    }

    [Fact]
    public async Task Registracija_sa_kratkom_lozinkom_vraca_400()
    {
        var response = await Anonymous().PostAsJsonAsync("/api/auth/register",
            new RegisterRequest("kratka@example.com", "123", "Ana", "Anic", "0601234567"));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ProblemAsync(response)).Detail.Should().Be("Lozinka mora imati najmanje osam znakova.");
    }

    [Fact]
    public async Task Pogresna_lozinka_vraca_401()
    {
        var response = await Anonymous().PostAsJsonAsync("/api/auth/login", new LoginRequest(ParentEmail, "pogresna-lozinka"));

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await ProblemAsync(response)).ErrorCode.Should().Be("INVALID_CREDENTIALS");
    }

    [Fact]
    public async Task Token_za_osvezavanje_se_moze_iskoristiti_samo_jednom()
    {
        var login = await Anonymous().PostAsJsonAsync("/api/auth/login", new LoginRequest(ParentEmail, ParentPassword));
        var tokens = await login.Content.ReadFromJsonAsync<TokenResponseDto>();

        var first = await Anonymous().PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(tokens!.RefreshToken));
        var second = await Anonymous().PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(tokens.RefreshToken));

        first.StatusCode.Should().Be(HttpStatusCode.OK);
        second.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Promena_zaboravljene_lozinke()
    {
        var forgot = await Anonymous().PostAsJsonAsync("/api/auth/forgot-password", new ForgotPasswordRequest(ParentEmail));
        forgot.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var token = await GetUserAsync(ParentEmail, u => u.PasswordResetToken);
        var reset = await Anonymous().PostAsJsonAsync("/api/auth/reset-password",
            new ResetPasswordRequest(token!, "NovaLozinka123!"));
        reset.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var login = await Anonymous().PostAsJsonAsync("/api/auth/login", new LoginRequest(ParentEmail, "NovaLozinka123!"));
        login.StatusCode.Should().Be(HttpStatusCode.OK);

        // vracamo staru lozinku da ne bi smetala ostalim testovima
        await Anonymous().PostAsJsonAsync("/api/auth/forgot-password", new ForgotPasswordRequest(ParentEmail));
        var again = await GetUserAsync(ParentEmail, u => u.PasswordResetToken);
        await Anonymous().PostAsJsonAsync("/api/auth/reset-password", new ResetPasswordRequest(again!, ParentPassword));
    }

    [Fact]
    public async Task Zaboravljena_lozinka_za_nepostojecu_adresu_ne_otkriva_nista()
    {
        var response = await Anonymous().PostAsJsonAsync("/api/auth/forgot-password",
            new ForgotPasswordRequest("niko@example.com"));

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Rezervacija_bez_prijave_vraca_401()
    {
        var response = await CreateReservationAsync(Anonymous(), NextMonday());

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("/api/admin/reservations")]
    [InlineData("/api/admin/statistics")]
    [InlineData("/api/admin/audit-logs")]
    [InlineData("/api/admin/packages")]
    public async Task Klijent_nema_pristup_administratorskim_rutama(string url)
    {
        var response = await (await ParentAsync()).GetAsync(url);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Administrator_ne_moze_da_pravi_rezervacije()
    {
        var response = await CreateReservationAsync(await AdminAsync(), NextMonday());

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Klijent_ne_vidi_i_ne_otkazuje_tudju_rezervaciju()
    {
        var reservation = await CreateReservationOkAsync(await ParentAsync(), NextMonday());
        var other = await NewParentAsync("radoznali@example.com");

        var get = await other.GetAsync($"/api/reservations/{reservation.Id}");
        var cancel = await CancelAsync(other, reservation.Id);

        get.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        cancel.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Javni_katalog_je_dostupan_bez_prijave()
    {
        var client = Anonymous();

        (await client.GetAsync("/api/packages")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetAsync("/api/timeslots")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetAsync("/health")).StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
