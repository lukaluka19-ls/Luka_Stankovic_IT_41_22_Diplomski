using FluentValidation;
using Igraonica.Application.Abstractions;
using Igraonica.Application.DTOs;
using Igraonica.Application.Options;
using Microsoft.Extensions.Options;

namespace Igraonica.Application.Validators;

public class CreateReservationRequestValidator : AbstractValidator<CreateReservationRequest>
{
    public CreateReservationRequestValidator(IOptions<BusinessRulesOptions> rules, IDateTimeProvider clock)
    {
        var maxAdvanceDays = rules.Value.MaxAdvanceBookingDays;

        RuleFor(x => x.ChildName)
            .NotEmpty().WithMessage("Ime deteta je obavezno.")
            .MaximumLength(100).WithMessage("Ime deteta moze imati najvise 100 znakova.");
        RuleFor(x => x.ChildAge).InclusiveBetween(1, 14)
            .WithMessage("Uzrast deteta mora biti izmedju 1 i 14 godina.");
        RuleFor(x => x.NumberOfChildren).InclusiveBetween(1, 40)
            .WithMessage("Broj dece mora biti izmedju 1 i 40.");
        RuleFor(x => x.EventDate)
            .Must(date => date > Today(clock))
            .WithMessage("Datum proslave mora biti u buducnosti.")
            .Must(date => date <= Today(clock).AddDays(maxAdvanceDays))
            .WithMessage($"Rezervacija se moze napraviti najvise {maxAdvanceDays} dana unapred.");
        RuleFor(x => x.TimeSlotId).NotEmpty().WithMessage("Termin je obavezan.");
        RuleFor(x => x.PackageId).NotEmpty().WithMessage("Paket je obavezan.");
    }

    private static DateOnly Today(IDateTimeProvider clock) => DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
}

public class CancelReservationRequestValidator : AbstractValidator<CancelReservationRequest>
{
    public CancelReservationRequestValidator(IOptions<BusinessRulesOptions> rules)
    {
        var minLength = rules.Value.MinCancellationReasonLength;

        RuleFor(x => x.Reason)
            .NotEmpty().WithMessage("Razlog otkazivanja je obavezan.")
            .Must(reason => reason is not null && reason.Trim().Length >= minLength)
            .WithMessage($"Razlog otkazivanja mora imati najmanje {minLength} znakova.")
            .MaximumLength(500).WithMessage("Razlog otkazivanja moze imati najvise 500 znakova.");
    }
}
