using FluentValidation;

namespace Trackwise.Application.Modules.Operations.FreightForwarding.Commands.CarrierCommands.UpdateCarrier;

internal sealed class UpdateCarrierValidator : AbstractValidator<UpdateCarrierCommand>
{
    public UpdateCarrierValidator()
    {
        RuleFor(c => c.Id)
            .NotEmpty();

        RuleFor(c => c.Name)
            .NotEmpty()
            .MaximumLength(200)
            .When(c => c.Name is not null);

        RuleFor(c => c.Type)
            .IsInEnum()
            .When(c => c.Type.HasValue);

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
