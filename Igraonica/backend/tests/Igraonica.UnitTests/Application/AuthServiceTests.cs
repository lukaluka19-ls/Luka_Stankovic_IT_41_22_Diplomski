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

public class AuthServiceTests
{
    private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();
    private readonly IRefreshTokenRepository _refreshTokenRepository = Substitute.For<IRefreshTokenRepository>();
    private readonly IOutboxRepository _outbox = Substitute.For<IOutboxRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly IPasswordHasher _hasher = Substitute.For<IPasswordHasher>();
    private readonly IJwtService _jwtService = Substitute.For<IJwtService>();
    private readonly FakeDateTimeProvider _clock = new(new DateTimeOffset(2026, 5, 1, 0, 0, 0, TimeSpan.Zero));

    private readonly AuthService _sut;

    public AuthServiceTests()
    {
        _hasher.Hash(Arg.Any<string>()).Returns(ci => "hash:" + ci.Arg<string>());
        _hasher.Verify(Arg.Any<string>(), Arg.Any<string>()).Returns(ci => ci.ArgAt<string>(1) == "hash:" + ci.ArgAt<string>(0));
        _jwtService.GenerateAccessToken(Arg.Any<User>()).Returns("access-token");
        _jwtService.GenerateRefreshTokenValue().Returns("refresh-token");

        _sut = new AuthService(
            _userRepository, _refreshTokenRepository, _outbox, _unitOfWork, _hasher, _jwtService, _clock,
            Options.Create(new JwtOptions { Key = "test-key", AccessTokenMinutes = 15, RefreshTokenDays = 7 }),
            Options.Create(new ClientOptions { BaseUrl = "http://localhost:5173" }));
    }

    private User ExistingUser(bool verified = true)
    {
        var user = User.Register("postoji@example.com", "hash:Lozinka123!", "Ana", "Jovanovic", "0641234567", "token", _clock.UtcNow);
        if (verified)
            user.VerifyEmail("token");
        return user;
    }

    // FZ-01: registracija
    [Fact]
    public async Task RegisterAsync_kreira_nepotvrdjen_nalog_i_salje_poruku_za_potvrdu()
    {
        var request = new RegisterRequest("Nova@Example.com", "Lozinka123!", "Ana", "Jovanovic", "0641234567");

        var result = await _sut.RegisterAsync(request, CancellationToken.None);

        result.Email.Should().Be("nova@example.com");
        result.IsEmailVerified.Should().BeFalse();
        result.Role.Should().Be(nameof(UserRole.Client));
        await _userRepository.Received(1).AddAsync(
            Arg.Is<User>(u => u.PasswordHash == "hash:Lozinka123!"), Arg.Any<CancellationToken>());
        await _outbox.Received(1).AddAsync(
            Arg.Is<OutboxMessage>(m => m.Type == OutboxMessageType.EmailVerification && m.Body.Contains("/verify-email?token=")),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RegisterAsync_odbija_duplikat_adrese()
    {
        _userRepository.EmailExistsAsync("zauzet@example.com", Arg.Any<CancellationToken>()).Returns(true);

        var request = new RegisterRequest("zauzet@example.com", "Lozinka123!", "Ana", "Jovanovic", "0641234567");
        var akcija = () => _sut.RegisterAsync(request, CancellationToken.None);

        await akcija.Should().ThrowAsync<DuplicateEmailException>();
    }

    // FZ-03: prijava i izdavanje para tokena
    [Fact]
    public async Task LoginAsync_izdaje_pristupni_token_i_token_za_osvezavanje()
    {
        var user = ExistingUser();
        _userRepository.GetByEmailAsync("postoji@example.com", Arg.Any<CancellationToken>()).Returns(user);

        var result = await _sut.LoginAsync(new LoginRequest("postoji@example.com", "Lozinka123!"), CancellationToken.None);

        result.AccessToken.Should().Be("access-token");
        result.RefreshToken.Should().Be("refresh-token");
        result.AccessTokenExpiresAt.Should().Be(_clock.UtcNow.AddMinutes(15));
        await _refreshTokenRepository.Received(1).AddAsync(
            Arg.Is<RefreshToken>(t => t.UserId == user.Id && t.ExpiresAt == _clock.UtcNow.AddDays(7)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task LoginAsync_sa_nepostojecim_nalogom_vraca_opstu_poruku()
    {
        var akcija = () => _sut.LoginAsync(new LoginRequest("nepostojeci@example.com", "Lozinka123!"), CancellationToken.None);

        var exception = await akcija.Should().ThrowAsync<InvalidCredentialsException>();
        exception.Which.Message.Should().Be("Pogresna adresa elektronske poste ili lozinka.");
    }

    [Fact]
    public async Task LoginAsync_sa_pogresnom_lozinkom_vraca_istu_poruku_kao_nepostojeci_nalog()
    {
        _userRepository.GetByEmailAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(ExistingUser());

        var akcija = () => _sut.LoginAsync(new LoginRequest("postoji@example.com", "PogresnaLozinka!"), CancellationToken.None);

        var exception = await akcija.Should().ThrowAsync<InvalidCredentialsException>();
        exception.Which.Message.Should().Be("Pogresna adresa elektronske poste ili lozinka.");
    }

    // FZ-02: potvrda adrese
    [Fact]
    public async Task VerifyEmailAsync_potvrdjuje_nalog_ispravnim_tokenom()
    {
        var user = ExistingUser(verified: false);
        _userRepository.GetByEmailVerificationTokenAsync("token", Arg.Any<CancellationToken>()).Returns(user);

        await _sut.VerifyEmailAsync("token", CancellationToken.None);

        user.IsEmailVerified.Should().BeTrue();
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task VerifyEmailAsync_odbija_nepoznat_token()
    {
        var akcija = () => _sut.VerifyEmailAsync("nepoznat", CancellationToken.None);

        await akcija.Should().ThrowAsync<InvalidTokenException>();
    }

    // FZ-04: ponovno slanje poruke za potvrdu
    [Fact]
    public async Task ResendVerificationAsync_salje_novu_poruku_nepotvrdjenom_korisniku()
    {
        var user = ExistingUser(verified: false);
        _userRepository.GetByEmailAsync(user.Email, Arg.Any<CancellationToken>()).Returns(user);

        await _sut.ResendVerificationAsync(user.Email, CancellationToken.None);

        user.EmailVerificationToken.Should().NotBe("token");
        await _outbox.Received(1).AddAsync(Arg.Any<OutboxMessage>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ResendVerificationAsync_ne_otkriva_da_li_nalog_postoji()
    {
        var akcija = () => _sut.ResendVerificationAsync("nepostojeci@example.com", CancellationToken.None);

        await akcija.Should().NotThrowAsync();
        await _outbox.DidNotReceive().AddAsync(Arg.Any<OutboxMessage>(), Arg.Any<CancellationToken>());
    }

    // FZ-05: obnavljanje pristupnog tokena
    [Fact]
    public async Task RefreshAsync_opoziva_stari_i_izdaje_novi_par_tokena()
    {
        var user = ExistingUser();
        var stari = RefreshToken.Create(user.Id, "stari", _clock.UtcNow, 7);
        _refreshTokenRepository.GetByTokenAsync("stari", Arg.Any<CancellationToken>()).Returns(stari);
        _userRepository.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);

        var result = await _sut.RefreshAsync("stari", CancellationToken.None);

        result.RefreshToken.Should().Be("refresh-token");
        stari.RevokedAt.Should().NotBeNull();
    }

    [Fact]
    public async Task RefreshAsync_odbija_opozvan_token()
    {
        var stari = RefreshToken.Create(Guid.NewGuid(), "stari", _clock.UtcNow, 7);
        stari.Revoke(_clock.UtcNow);
        _refreshTokenRepository.GetByTokenAsync("stari", Arg.Any<CancellationToken>()).Returns(stari);

        var akcija = () => _sut.RefreshAsync("stari", CancellationToken.None);

        await akcija.Should().ThrowAsync<InvalidTokenException>();
    }

    [Fact]
    public async Task RefreshAsync_odbija_istekao_token()
    {
        var stari = RefreshToken.Create(Guid.NewGuid(), "stari", _clock.UtcNow, 7);
        _refreshTokenRepository.GetByTokenAsync("stari", Arg.Any<CancellationToken>()).Returns(stari);
        _clock.Advance(TimeSpan.FromDays(8));

        var akcija = () => _sut.RefreshAsync("stari", CancellationToken.None);

        await akcija.Should().ThrowAsync<InvalidTokenException>();
    }

    // FZ-06: promena zaboravljene lozinke
    [Fact]
    public async Task ForgotPasswordAsync_salje_link_za_promenu_lozinke()
    {
        var user = ExistingUser();
        _userRepository.GetByEmailAsync(user.Email, Arg.Any<CancellationToken>()).Returns(user);

        await _sut.ForgotPasswordAsync(user.Email, CancellationToken.None);

        user.PasswordResetToken.Should().NotBeNull();
        user.PasswordResetTokenExpiresAt.Should().Be(_clock.UtcNow.AddHours(1));
        await _outbox.Received(1).AddAsync(
            Arg.Is<OutboxMessage>(m => m.Type == OutboxMessageType.PasswordReset && m.Body.Contains("/reset-password?token=")),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ForgotPasswordAsync_za_nepostojecu_adresu_tiho_zavrsava()
    {
        var akcija = () => _sut.ForgotPasswordAsync("nepostojeci@example.com", CancellationToken.None);

        await akcija.Should().NotThrowAsync();
        await _outbox.DidNotReceive().AddAsync(Arg.Any<OutboxMessage>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ResetPasswordAsync_postavlja_novu_lozinku()
    {
        var user = ExistingUser();
        user.RequestPasswordReset("reset", _clock.UtcNow.AddHours(1));
        _userRepository.GetByPasswordResetTokenAsync("reset", Arg.Any<CancellationToken>()).Returns(user);

        await _sut.ResetPasswordAsync("reset", "NovaLozinka1!", CancellationToken.None);

        user.PasswordHash.Should().Be("hash:NovaLozinka1!");
    }
}
