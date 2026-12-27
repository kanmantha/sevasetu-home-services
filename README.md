# SevaSetu

Original-brand home services marketplace sample (not affiliated with Urban Company).

## Stack
- .NET 10 / C# (latest installed SDK)
- ASP.NET Core Web API
- Blazor Web App (Interactive Server) + MudBlazor
- EF Core + PostgreSQL
- ASP.NET Core Identity + JWT + refresh tokens
- SignalR notifications
- FluentValidation, Serilog, Swagger

## Projects
- src/HomeServices.Domain - entities/enums
- src/HomeServices.Application - interfaces/contracts
- src/HomeServices.Infrastructure - EF Core, Identity, services, seed, storage
- src/HomeServices.API - REST API (/api/v1)
- src/HomeServices.Web - MudBlazor portals (customer/pro/admin)
- src/HomeServices.Shared - DTOs
- 	ests/HomeServices.UnitTests - unit tests

## Local setup (Windows)
1. Install .NET 10 SDK and PostgreSQL 16+.
2. Create DB (or use existing local Postgres):
   `powershell
   ='postgres'
   & 'C:\Program Files\PostgreSQL\16\bin\createdb.exe' -h localhost -U postgres homeservices
   `
3. Configure secrets (preferred via env vars; ppsettings.Development.json has local-only defaults):
   - ConnectionStrings__DefaultConnection
   - Jwt__Key (min 32 chars, random/secret)
4. Run API (applies migrations + seeds demo data on startup):
   `powershell
   cd E:\URBAN_CLAP_TIRE2
   ='Development'
   dotnet run --project src/HomeServices.API/HomeServices.API.csproj --urls http://localhost:5151
   `
5. Run Web (new terminal):
   `powershell
   cd E:\URBAN_CLAP_TIRE2
   ='Development'
   dotnet run --project src/HomeServices.Web/HomeServices.Web.csproj --urls http://localhost:5068
   `
6. Open:
   - Web: http://localhost:5068
   - Swagger: http://localhost:5151/swagger
   - Health: http://localhost:5151/health

## Demo credentials (Development seed)
- Admin: dmin@sevasetu.local / Admin@12345
- Customer: customer@sevasetu.local / Customer@12345
- Professional: pro@sevasetu.local / Pro@12345

## Dev payment/OTP behavior
- OTP is mock (dev code: 123456).
- Razorpay is mock-safe when Razorpay:Enabled=false; verify accepts dev_signature.

## What is implemented
- Customer: register/login, browse services, location selection, cart/checkout, booking creation, booking history/detail, cancel, mock payment, review, support tickets.
- Professional: dashboard, job status updates, availability, service areas, KYC document upload (private storage).
- Admin: dashboard, bookings, assign professional, approve/suspend pros, review KYC docs, catalog/category/service/city/locality/coupon creation, reports + CSV/XLS export, refunds, broadcast notifications.
- Platform: EF migration, seed data (Telangana launch cities + localities), JWT auth, role policies, rate limiting, audit middleware, secure file storage, SignalR hub.

## Notes
- Do not use dev secrets/passwords in production. Set secrets via environment variables or a secret manager.
- Real Razorpay capture/refund/webhook reconciliation should be completed before production payments.
