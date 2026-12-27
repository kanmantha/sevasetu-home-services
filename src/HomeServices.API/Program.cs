using System.Text;
using System.Threading.RateLimiting;
using FluentValidation;
using FluentValidation.AspNetCore;
using HomeServices.API.Hubs;
using HomeServices.API.Middleware;
using HomeServices.API.Services;
using HomeServices.API.Validators;
using HomeServices.Application.Interfaces;
using HomeServices.Infrastructure;
using HomeServices.Infrastructure.Persistence;
using HomeServices.Infrastructure.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((ctx, lc) => lc
    .ReadFrom.Configuration(ctx.Configuration)
    .Enrich.FromLogContext()
    .WriteTo.Console());

builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddScoped<ICurrentUserService, CurrentUserService>();
builder.Services.AddScoped<IPaymentGateway, RazorpayPaymentGateway>();
builder.Services.AddScoped<INotificationService, SignalRNotificationService>();
builder.Services.AddScoped<BookingService>();

builder.Services.AddHttpContextAccessor();
builder.Services.AddValidatorsFromAssemblyContaining<RegisterRequestValidator>();
builder.Services.AddFluentValidationAutoValidation();

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownNetworks.Clear();
    options.KnownProxies.Clear();
});

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddSignalR();
builder.Services.AddHealthChecks().AddDbContextCheck<AppDbContext>("postgres");

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddFixedWindowLimiter(\"api\", limiter =>
    {
        limiter.PermitLimit = 120;
        limiter.Window = TimeSpan.FromMinutes(1);
        limiter.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
        limiter.QueueLimit = 20;
    });
    options.AddFixedWindowLimiter(\"auth\", limiter =>
    {
        limiter.PermitLimit = 20;
        limiter.Window = TimeSpan.FromMinutes(1);
        limiter.QueueLimit = 0;
    });
});

builder.Services.AddCors(options =>
{
    options.AddPolicy(\"web\", p => p
        .WithOrigins(builder.Configuration.GetSection(\"Cors:Origins\").Get<string[]>() ?? new[] { \"https://localhost:7222\", \"http://localhost:5222\", \"https://localhost:7151\", \"http://localhost:5151\" })
        .AllowAnyHeader()
        .AllowAnyMethod()
        .AllowCredentials());
});

var jwt = builder.Configuration.GetSection(\"Jwt\");
var jwtKey = jwt[\"Key\"] ?? throw new InvalidOperationException(\"Jwt:Key must be configured via environment variable Jwt__Key.\");
if (jwtKey.Length < 32 || (!builder.Environment.IsDevelopment() && jwtKey.Contains(\"DEV_ONLY\")))
    throw new InvalidOperationException(\"Jwt:Key must be a strong random secret of at least 32 characters (set Jwt__Key).\");
var key = Encoding.UTF8.GetBytes(jwtKey);
builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
}).AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer = jwt[\"Issuer\"],
        ValidAudience = jwt[\"Audience\"],
        IssuerSigningKey = new SymmetricSecurityKey(key),
        ClockSkew = TimeSpan.FromMinutes(1)
    };
    options.Events = new JwtBearerEvents
    {
        OnMessageReceived = context =>
        {
            var accessToken = context.Request.Query[\"access_token\"];
            var path = context.HttpContext.Request.Path;
            if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments(\"/hubs\"))
                context.Token = accessToken;
            return Task.CompletedTask;
        }
    };
});

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(\"AdminOnly\", p => p.RequireRole(\"Admin\"));
    options.AddPolicy(\"ProfessionalOnly\", p => p.RequireRole(\"Professional\"));
    options.AddPolicy(\"CustomerOnly\", p => p.RequireRole(\"Customer\"));
});

var app = builder.Build();
app.UseForwardedHeaders();

app.Use(async (context, next) =>
{
    context.Response.Headers[\"X-Content-Type-Options\"] = \"nosniff\";
    context.Response.Headers[\"X-Frame-Options\"] = \"DENY\";
    context.Response.Headers[\"Referrer-Policy\"] = \"strict-origin-when-cross-origin\";
    context.Response.Headers[\"Permissions-Policy\"] = \"camera=(), microphone=(), geolocation=(self)\";
    context.Response.Headers[\"X-XSS-Protection\"] = \"0\";
    if (!app.Environment.IsDevelopment())
        context.Response.Headers[\"Strict-Transport-Security\"] = \"max-age=31536000; includeSubDomains\";
    await next();
});

app.UseMiddleware<ExceptionMiddleware>();
app.UseSerilogRequestLogging();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

if (!string.Equals(Environment.GetEnvironmentVariable(\"RENDER\"), \"true\", StringComparison.OrdinalIgnoreCase))
    app.UseHttpsRedirection();
app.UseCors(\"web\");
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.UseMiddleware<AuditMiddleware>();

app.MapControllers().RequireRateLimiting(\"api\");
app.MapHub<NotificationsHub>(\"/hubs/notifications\");
app.MapGet(\"/health\", () => Results.Ok(new { status = \"ok\", time = DateTime.UtcNow }));
app.MapHealthChecks(\"/health/ready\");

await SeedData.EnsureSeededAsync(app.Services, app.Configuration);

app.Run();

public partial class Program { }
