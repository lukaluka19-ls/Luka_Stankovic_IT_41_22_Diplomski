using FluentValidation;
using Igraonica.Application.DTOs;

namespace Igraonica.Application.Validators;

public class UpdatePackageRequestValidator : AbstractValidator<UpdatePackageRequest>
{
    public UpdatePackageRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Naziv paketa je obavezan.").MaximumLength(100);
        RuleFor(x => x.Description).NotEmpty().WithMessage("Opis paketa je obavezan.").MaximumLength(1000);
        RuleFor(x => x.BasePrice).GreaterThanOrEqualTo(0).WithMessage("Osnovna cena ne sme biti negativna.");
        RuleFor(x => x.PricePerChild).GreaterThanOrEqualTo(0).WithMessage("Cena po detetu ne sme biti negativna.");
    }
}

public class CreateTimeSlotRequestValidator : AbstractValidator<CreateTimeSlotRequest>
{
    public CreateTimeSlotRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Naziv termina je obavezan.").MaximumLength(100);
        RuleFor(x => x.EndTime).GreaterThan(x => x.StartTime)
            .WithMessage("Vreme zavrsetka mora biti posle vremena pocetka.");
    }
}
