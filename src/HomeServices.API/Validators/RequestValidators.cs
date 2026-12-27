using FluentValidation;
using HomeServices.Shared.Contracts;

namespace HomeServices.API.Validators;

public class RegisterRequestValidator : AbstractValidator<RegisterRequest>
{
    public RegisterRequestValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(200);
        RuleFor(x => x.PhoneNumber).NotEmpty().Matches(@"^[6-9]\d{9}$").WithMessage("Enter a valid 10-digit Indian mobile number.");
        RuleFor(x => x.Password).NotEmpty().MinimumLength(8).MaximumLength(100)
            .Matches(@"[0-9]").WithMessage("Password must include a digit.");
        RuleFor(x => x.Role).Must(r => r is "Customer" or "Professional");
    }
}

public class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.EmailOrPhone).NotEmpty();
        RuleFor(x => x.Password).NotEmpty();
    }
}

public class UpsertAddressRequestValidator : AbstractValidator<UpsertAddressRequest>
{
    public UpsertAddressRequestValidator()
    {
        RuleFor(x => x.Label).NotEmpty().MaximumLength(50);
        RuleFor(x => x.Line1).NotEmpty().MaximumLength(200);
        RuleFor(x => x.CityId).NotEmpty();
        RuleFor(x => x.Pincode).Matches(@"^\d{6}$").When(x => !string.IsNullOrWhiteSpace(x.Pincode));
        RuleFor(x => x.Latitude).InclusiveBetween(-90m, 90m).When(x => x.Latitude.HasValue);
        RuleFor(x => x.Longitude).InclusiveBetween(-180m, 180m).When(x => x.Longitude.HasValue);
    }
}

public class CreateBookingRequestValidator : AbstractValidator<CreateBookingRequest>
{
    public CreateBookingRequestValidator()
    {
        RuleFor(x => x.AddressId).NotEmpty();
        RuleFor(x => x.ScheduledDate).GreaterThanOrEqualTo(DateOnly.FromDateTime(DateTime.UtcNow));
        RuleFor(x => x.Items).NotEmpty();
        RuleForEach(x => x.Items).ChildRules(i =>
        {
            i.RuleFor(y => y.ServiceId).NotEmpty();
            i.RuleFor(y => y.Quantity).InclusiveBetween(1, 20);
        });
    }
}

public class UpdateBookingStatusRequestValidator : AbstractValidator<UpdateBookingStatusRequest>
{
    public UpdateBookingStatusRequestValidator()
    {
        RuleFor(x => x.Status).NotEmpty().MaximumLength(40);
        RuleFor(x => x.Notes).MaximumLength(500);
    }
}

public class OtpRequestValidator : AbstractValidator<OtpRequest>
{
    public OtpRequestValidator() => RuleFor(x => x.PhoneNumber).Matches(@"^[6-9]\d{9}$");
}
