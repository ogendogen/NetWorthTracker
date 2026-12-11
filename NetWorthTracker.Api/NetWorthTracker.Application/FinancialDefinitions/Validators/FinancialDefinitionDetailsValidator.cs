using FluentValidation;
using NetWorthTracker.Application.FinancialDefinitions.Models;
using NetWorthTracker.Domain.FinancialDefinitions.Models;

namespace NetWorthTracker.Application.FinancialDefinitions.Validators;

public sealed class FinancialDefinitionDetailsValidator : AbstractValidator<FinancialDefinitionDetails>
{
    public FinancialDefinitionDetailsValidator()
    {
        RuleFor(details => details.Name)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Enter a name.")
            .Must(name => name.Trim().Length <= FinancialDefinition.NameMaxLength)
            .WithMessage($"The name must be {FinancialDefinition.NameMaxLength} characters or fewer.")
            .Must(name => !name.Contains('\0')).WithMessage("The name cannot contain a null character.")
            .OverridePropertyName("name");

        RuleFor(details => details.Notes)
            .MaximumLength(FinancialDefinition.NotesMaxLength)
            .WithMessage($"Notes must be {FinancialDefinition.NotesMaxLength} characters or fewer.")
            .Must(notes => notes is null || !notes.Contains('\0'))
            .WithMessage("Notes cannot contain a null character.")
            .OverridePropertyName("notes");
    }
}
