namespace HomeServices.Shared.Contracts;

public record RegisterRequest(string FullName, string Email, string PhoneNumber, string Password, string Role)
{
    public string FullName { get; set; } = FullName;
    public string Email { get; set; } = Email;
    public string PhoneNumber { get; set; } = PhoneNumber;
    public string Password { get; set; } = Password;
    public string Role { get; set; } = Role;
}
public record LoginRequest(string EmailOrPhone, string Password);
public record RefreshTokenRequest(string RefreshToken);
public record OtpRequest(string PhoneNumber);
public record OtpVerifyRequest(string PhoneNumber, string Code);
public record AuthResponse(string AccessToken, string RefreshToken, DateTime ExpiresAtUtc, Guid UserId, string FullName, string Email, string Role);

public record UserProfileDto(Guid Id, string FullName, string? Email, string? PhoneNumber, string? ProfilePhotoUrl, Guid? CityId, string? CityName);
public record UpdateProfileRequest(string FullName, string? Email, Guid? CityId)
{
    public string FullName { get; set; } = FullName;
    public string? Email { get; set; } = Email;
    public Guid? CityId { get; set; } = CityId;
}

public record AddressDto(Guid Id, string Label, string Line1, string? Line2, string? Landmark, Guid CityId, string? CityName, Guid? LocalityId, string? LocalityName, string? Pincode, decimal? Latitude, decimal? Longitude, bool IsDefault);
public record UpsertAddressRequest(string Label, string Line1, string? Line2, string? Landmark, Guid CityId, Guid? LocalityId, string? Pincode, decimal? Latitude, decimal? Longitude, bool IsDefault)
{
    public string Label { get; set; } = Label;
    public string Line1 { get; set; } = Line1;
    public string? Line2 { get; set; } = Line2;
    public string? Landmark { get; set; } = Landmark;
    public Guid CityId { get; set; } = CityId;
    public Guid? LocalityId { get; set; } = LocalityId;
    public string? Pincode { get; set; } = Pincode;
    public decimal? Latitude { get; set; } = Latitude;
    public decimal? Longitude { get; set; } = Longitude;
    public bool IsDefault { get; set; } = IsDefault;
}
