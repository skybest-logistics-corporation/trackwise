using FluentValidation;

namespace Trackwise.Application.Modules.Operations.FreightForwarding.Commands.CarrierCommands.CreateCarrier;

internal sealed class CreateCarrierValidator : AbstractValidator<CreateCarrierCommand>
{
    public CreateCarrierValidator()
    {
        RuleFor(c => c.Code)
            .NotEmpty()
            .MaximumLength(20);

        RuleFor(c => c.Name)
            .NotEmpty()
            .MaximumLength(200);

        RuleFor(c => c.Type)
            .IsInEnum();

        RuleFor(c => c.ScacCode)
            .MaximumLength(10)
            .When(c => c.ScacCode is not null);

        RuleFor(c => c.IataCode)
            .MaximumLength(10)
            .When(c => c.IataCode is not null);

        RuleFor(c => c.AccountNumber)
            .MaximumLength(50)
            .When(c => c.AccountNumber is not null);

        RuleFor(c => c.ContactEmail)
            .EmailAddress()
            .MaximumLength(150)
            .When(c => !string.IsNullOrWhiteSpace(c.ContactEmail));

        RuleFor(c => c.ContactPhone)
            .MaximumLength(50)
            .When(c => c.ContactPhone is not null);
    }
}
