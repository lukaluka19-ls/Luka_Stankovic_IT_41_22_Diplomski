using Igraonica.Application.Abstractions;
using Igraonica.Application.DTOs;
using Igraonica.Application.Emails;
using Igraonica.Application.Mappings;
using Igraonica.Application.Options;
using Igraonica.Domain.Entities;
using Igraonica.Domain.Enums;
using Igraonica.Domain.Exceptions;
using Igraonica.Domain.Repositories;
using Microsoft.Extensions.Options;

namespace Igraonica.Application.Services;

public class AuthService : IAuthService
{
    private readonly IUserRepository _userRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IOutboxRepository _outbox;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IJwtService _jwtService;
    private readonly IDateTimeProvider _clock;
    private readonly JwtOptions _jwtOptions;
    private readonly ClientOptions _clientOptions;

    public AuthService(
        IUserRepository userRepository,
        IRefreshTokenRepository refreshTokenRepository,
        IOutboxRepository outbox,
        IUnitOfWork unitOfWork,
        IPasswordHasher passwordHasher,
        IJwtService jwtService,
        IDateTimeProvider clock,
        IOptions<JwtOptions> jwtOptions,
        IOptions<ClientOptions> clientOptions)
    {
        _userRepository = userRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _outbox = outbox;
        _unitOfWork = unitOfWork;
        _passwordHasher = passwordHasher;
        _jwtService = jwtService;
        _clock = clock;
        _jwtOptions = jwtOptions.Value;
        _clientOptions = clientOptions.Value;
    }

    public async Task<UserDto> RegisterAsync(RegisterRequest request, CancellationToken ct)
    {
        if (await _userRepository.EmailExistsAsync(request.Email, ct))
            throw new DuplicateEmailException("Nalog sa ovom adresom elektronske poste vec postoji.");

        var verificationToken = NewToken();
        var user = User.Register(request.Email, _passwordHasher.Hash(request.Password), request.FirstName,
            request.LastName, request.PhoneNumber, verificationToken, _clock.UtcNow);

        await _userRepository.AddAsync(user, ct);
        await QueueVerificationEmailAsync(user, verificationToken, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return user.ToDto();
    }

    public async Task<TokenResponseDto> LoginAsync(LoginRequest request, CancellationToken ct)
    {
        var user = await _userRepository.GetByEmailAsync(request.Email, ct);

        // Ista poruka i za nepostojecu adresu i za pogresnu lozinku,
        // da se ne bi otkrilo da li nalog postoji.
        if (user is null || !_passwordHasher.Verify(request.Password, user.PasswordHash))
            throw new InvalidCredentialsException("Pogresna adresa elektronske poste ili lozinka.");

        return await IssueTokensAsync(user, ct);
    }

    public async Task VerifyEmailAsync(string token, CancellationToken ct)
    {
        var user = await _userRepository.GetByEmailVerificationTokenAsync(token, ct)
            ?? throw new InvalidTokenException("Token za potvrdu naloga nije ispravan.");

        user.VerifyEmail(token);
        await _unitOfWork.SaveChangesAsync(ct);
    }

    public async Task ResendVerificationAsync(string email, CancellationToken ct)
    {
        var user = await _userRepository.GetByEmailAsync(email, ct);

        // Ako nalog ne postoji ili je vec potvrdjen, ne radimo nista i ne javljamo gresku.
        if (user is null || user.IsEmailVerified)
            return;

        var token = NewToken();
        user.RegenerateVerificationToken(token);

        await QueueVerificationEmailAsync(user, token, ct);
        await _unitOfWork.SaveChangesAsync(ct);
    }

    public async Task<TokenResponseDto> RefreshAsync(string refreshToken, CancellationToken ct)
    {
        var existing = await _refreshTokenRepository.GetByTokenAsync(refreshToken, ct)
            ?? throw new InvalidTokenException("Token za osvezavanje nije ispravan.");

        if (!existing.IsActive(_clock.UtcNow))
            throw new InvalidTokenException("Token za osvezavanje je istekao ili opozvan.");

        var user = await _userRepository.GetByIdAsync(existing.UserId, ct)
            ?? throw new InvalidTokenException("Korisnik vise ne postoji.");

        existing.Revoke(_clock.UtcNow);

        return await IssueTokensAsync(user, ct);
    }

    public async Task ForgotPasswordAsync(string email, CancellationToken ct)
    {
        var user = await _userRepository.GetByEmailAsync(email, ct);
        if (user is null)
            return;

        var token = NewToken();
        user.RequestPasswordReset(token, _clock.UtcNow.AddHours(1));

        var resetUrl = $"{_clientOptions.BaseUrl}/reset-password?token={token}";
        var (subject, body) = EmailTemplates.PasswordReset(user.FirstName, resetUrl);
        await _outbox.AddAsync(
            OutboxMessage.Create(OutboxMessageType.PasswordReset, user.Email, subject, body, _clock.UtcNow), ct);

        await _unitOfWork.SaveChangesAsync(ct);
    }

    public async Task ResetPasswordAsync(string token, string newPassword, CancellationToken ct)
    {
        var user = await _userRepository.GetByPasswordResetTokenAsync(token, ct)
            ?? throw new InvalidTokenException("Token za promenu lozinke nije ispravan.");

        user.ResetPassword(token, _passwordHasher.Hash(newPassword), _clock.UtcNow);
        await _unitOfWork.SaveChangesAsync(ct);
    }

    private async Task QueueVerificationEmailAsync(User user, string token, CancellationToken ct)
    {
        var verifyUrl = $"{_clientOptions.BaseUrl}/verify-email?token={token}";
        var (subject, body) = EmailTemplates.EmailVerification(user.FirstName, verifyUrl);
        await _outbox.AddAsync(
            OutboxMessage.Create(OutboxMessageType.EmailVerification, user.Email, subject, body, _clock.UtcNow), ct);
    }

    private async Task<TokenResponseDto> IssueTokensAsync(User user, CancellationToken ct)
    {
        var accessToken = _jwtService.GenerateAccessToken(user);
        var refreshTokenValue = _jwtService.GenerateRefreshTokenValue();

        await _refreshTokenRepository.AddAsync(
            RefreshToken.Create(user.Id, refreshTokenValue, _clock.UtcNow, _jwtOptions.RefreshTokenDays), ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return new TokenResponseDto(
            accessToken,
            refreshTokenValue,
            _clock.UtcNow.AddMinutes(_jwtOptions.AccessTokenMinutes),
            user.ToDto());
    }

    private static string NewToken() => Guid.NewGuid().ToString("N");
}
