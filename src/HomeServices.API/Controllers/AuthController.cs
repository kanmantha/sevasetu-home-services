using HomeServices.Application.Interfaces;
using HomeServices.Domain.Entities;
using HomeServices.Infrastructure.Persistence;
using HomeServices.Shared.Contracts;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HomeServices.API.Controllers;

[ApiController]
[Route("api/v1/auth")]
public class AuthController : ControllerBase
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<IdentityRole<Guid>> _roleManager;
    private readonly IJwtTokenService _jwt;
    private readonly IOtpService _otp;
    private readonly AppDbContext _db;

    public AuthController(UserManager<ApplicationUser> userManager, RoleManager<IdentityRole<Guid>> roleManager, IJwtTokenService jwt, IOtpService otp, AppDbContext db)
    { _userManager = userManager; _roleManager = roleManager; _jwt = jwt; _otp = otp; _db = db; }

    [HttpPost("register")]
    public async Task<ActionResult<ApiResponse<AuthResponse>>> Register(RegisterRequest req)
    {
        var role = (req.Role ?? "Customer").Trim();
        if (role is not ("Customer" or "Professional")) return BadRequest(ApiResponse<AuthResponse>.Fail("Role must be Customer or Professional."));
        if (await _userManager.FindByEmailAsync(req.Email) != null) return BadRequest(ApiResponse<AuthResponse>.Fail("Email already registered."));
        if (!string.IsNullOrWhiteSpace(req.PhoneNumber))
        {
            var phoneExists = await _userManager.Users.AnyAsync(u => u.PhoneNumber == req.PhoneNumber);
            if (phoneExists) return BadRequest(ApiResponse<AuthResponse>.Fail("Phone number already registered."));
        }

        var user = new ApplicationUser
        {
            UserName = req.Email,
            Email = req.Email,
            PhoneNumber = req.PhoneNumber,
            FullName = req.FullName,
            EmailConfirmed = false,
            PhoneNumberConfirmed = false,
            IsActive = true
        };
        var result = await _userManager.CreateAsync(user, req.Password);
        if (!result.Succeeded) return BadRequest(ApiResponse<AuthResponse>.Fail("Registration failed", result.Errors.Select(e => e.Description)));

        if (!await _roleManager.RoleExistsAsync(role)) await _roleManager.CreateAsync(new IdentityRole<Guid>(role));
        await _userManager.AddToRoleAsync(user, role);

        if (role == "Customer") _db.CustomerProfiles.Add(new CustomerProfile { UserId = user.Id });
        else _db.ProfessionalProfiles.Add(new ProfessionalProfile { UserId = user.Id });

        await _db.SaveChangesAsync();

        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        var auth = await _jwt.CreateAuthResponseAsync(user.Id, ip);
        return Ok(ApiResponse<AuthResponse>.Ok(auth, "Registered successfully."));
    }

    [HttpPost("login")]
    public async Task<ActionResult<ApiResponse<AuthResponse>>> Login(LoginRequest req)
    {
        ApplicationUser? user = req.EmailOrPhone.Contains('@')
            ? await _userManager.FindByEmailAsync(req.EmailOrPhone)
            : await _userManager.Users.FirstOrDefaultAsync(u => u.PhoneNumber == req.EmailOrPhone);

        if (user == null || !user.IsActive) return Unauthorized(ApiResponse<AuthResponse>.Fail("Invalid credentials."));
        var ok = await _userManager.CheckPasswordAsync(user, req.Password);
        if (!ok) return Unauthorized(ApiResponse<AuthResponse>.Fail("Invalid credentials."));

        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        var auth = await _jwt.CreateAuthResponseAsync(user.Id, ip);
        return Ok(ApiResponse<AuthResponse>.Ok(auth, "Logged in."));
    }

    [HttpPost("otp/send")]
    public async Task<ActionResult<ApiResponse<object>>> SendOtp(OtpRequest req)
    {
        var code = await _otp.GenerateOtpAsync(req.PhoneNumber);
        // Never return code in production; mock provider logs it.
        var isDev = HttpContext.RequestServices.GetRequiredService<IHostEnvironment>().IsDevelopment();
        return Ok(ApiResponse<object>.Ok(new { sent = true, devCode = isDev ? code : null }, "OTP sent."));
    }

    [HttpPost("otp/verify")]
    public async Task<ActionResult<ApiResponse<object>>> VerifyOtp(OtpVerifyRequest req)
    {
        var ok = await _otp.VerifyOtpAsync(req.PhoneNumber, req.Code);
        if (!ok) return BadRequest(ApiResponse<object>.Fail("Invalid or expired OTP."));
        var user = await _userManager.Users.FirstOrDefaultAsync(u => u.PhoneNumber == req.PhoneNumber);
        if (user != null) { user.PhoneNumberConfirmed = true; await _userManager.UpdateAsync(user); }
        return Ok(ApiResponse<object>.Ok(new { verified = true }, "OTP verified."));
    }

    [HttpPost("refresh")]
    public async Task<ActionResult<ApiResponse<AuthResponse>>> Refresh(RefreshTokenRequest req)
    {
        var token = await _db.RefreshTokens.Include(t => t.User).FirstOrDefaultAsync(t => t.Token == req.RefreshToken);
        if (token == null || !token.IsActive) return Unauthorized(ApiResponse<AuthResponse>.Fail("Invalid refresh token."));

        token.RevokedAtUtc = DateTime.UtcNow;
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        var auth = await _jwt.CreateAuthResponseAsync(token.UserId, ip);
        token.ReplacedByToken = auth.RefreshToken;
        await _db.SaveChangesAsync();
        return Ok(ApiResponse<AuthResponse>.Ok(auth));
    }
}
