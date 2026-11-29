using FluentValidation;
using Igraonica.Application.DTOs;

namespace Igraonica.Application.Validators;

public class RegisterRequestValidator : AbstractValidator<RegisterRequest>
{
    public RegisterRequestValidator()
    {
        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("Adresa elektronske poste je obavezna.")
            .EmailAddress().WithMessage("Adresa elektronske poste nije ispravna.")
            .MaximumLength(256);
        RuleFor(x => x.Password)
            .NotEmpty().WithMessage("Lozinka je obavezna.")
            .MinimumLength(8).WithMessage("Lozinka mora imati najmanje osam znakova.");
        RuleFor(x => x.FirstName).NotEmpty().WithMessage("Ime je obavezno.").MaximumLength(100);
        RuleFor(x => x.LastName).NotEmpty().WithMessage("Prezime je obavezno.").MaximumLength(100);
        RuleFor(x => x.PhoneNumber).NotEmpty().WithMessage("Broj telefona je obavezan.").MaximumLength(30);
    }
}

public class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().WithMessage("Adresa elektronske poste je obavezna.");
        RuleFor(x => x.Password).NotEmpty().WithMessage("Lozinka je obavezna.");
    }
}

public class ResetPasswordRequestValidator : AbstractValidator<ResetPasswordRequest>
{
    public ResetPasswordRequestValidator()
    {
        RuleFor(x => x.Token).NotEmpty().WithMessage("Token je obavezan.");
        RuleFor(x => x.NewPassword)
            .NotEmpty().WithMessage("Lozinka je obavezna.")
            .MinimumLength(8).WithMessage("Lozinka mora imati najmanje osam znakova.");
    }
}
