using FluentValidation;
using HammerBudget.Domain.Enums;

namespace HammerBudget.Application.Users;

public class CreateUserRequestValidator : AbstractValidator<CreateUserRequest>
{
    public CreateUserRequestValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(320);
        RuleFor(x => x.Role).IsInEnum();
        RuleFor(x => x.AuthProvider).IsInEnum();

        When(x => x.Role is UserRole.COUNTRY_MANAGER or UserRole.COUNTRY_FINANCE or UserRole.COUNTRY_HR, () =>
        {
            RuleFor(x => x.CountryCode)
                .NotEmpty()
                .WithMessage("CountryCode is required for Country Manager, Country Finance, and Country HR.")
                .MaximumLength(8);
        });

        When(x => x.Role is UserRole.HIGH_BOARD or UserRole.SYSTEM_ADMIN, () =>
        {
            RuleFor(x => x.CountryCode)
                .Must(string.IsNullOrWhiteSpace)
                .WithMessage("High Board and System Admin are global roles and must not have a CountryCode.");
        });
    }
}

public class UpdateUserRequestValidator : AbstractValidator<UpdateUserRequest>
{
    public UpdateUserRequestValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Role).IsInEnum();
        RuleFor(x => x.RowVersionBase64).NotEmpty();
        RuleFor(x => x.Reason).MaximumLength(500);

        When(x => x.Role is UserRole.COUNTRY_MANAGER or UserRole.COUNTRY_FINANCE or UserRole.COUNTRY_HR, () =>
        {
            RuleFor(x => x.CountryCode)
                .NotEmpty()
                .WithMessage("CountryCode is required for Country Manager, Country Finance, and Country HR.")
                .MaximumLength(8);
        });

        When(x => x.Role is UserRole.HIGH_BOARD or UserRole.SYSTEM_ADMIN, () =>
        {
            RuleFor(x => x.CountryCode)
                .Must(string.IsNullOrWhiteSpace)
                .WithMessage("High Board and System Admin are global roles and must not have a CountryCode.");
        });
    }
}

public class UserActionReasonRequestValidator : AbstractValidator<UserActionReasonRequest>
{
    public UserActionReasonRequestValidator()
    {
        RuleFor(x => x.Reason)
            .NotEmpty()
            .WithMessage("A reason is required for this action.")
            .MaximumLength(500);
    }
}
