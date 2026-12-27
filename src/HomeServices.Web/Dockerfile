# syntax=docker/dockerfile:1
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY HomeServices.slnx ./
COPY src/HomeServices.Domain/HomeServices.Domain.csproj src/HomeServices.Domain/
COPY src/HomeServices.Shared/HomeServices.Shared.csproj src/HomeServices.Shared/
COPY src/HomeServices.Application/HomeServices.Application.csproj src/HomeServices.Application/
COPY src/HomeServices.Infrastructure/HomeServices.Infrastructure.csproj src/HomeServices.Infrastructure/
COPY src/HomeServices.API/HomeServices.API.csproj src/HomeServices.API/
COPY src/HomeServices.Web/HomeServices.Web.csproj src/HomeServices.Web/
COPY tests/HomeServices.UnitTests/HomeServices.UnitTests.csproj tests/HomeServices.UnitTests/
COPY tests/HomeServices.IntegrationTests/HomeServices.IntegrationTests.csproj tests/HomeServices.IntegrationTests/
RUN dotnet restore HomeServices.slnx
COPY . .
RUN dotnet publish src/HomeServices.Web/HomeServices.Web.csproj -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "HomeServices.Web.dll"]
