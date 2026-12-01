# ---------- Build ----------
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build

WORKDIR /src

COPY . .

RUN dotnet restore tools/SeedDemo/SeedDemo.csproj

RUN dotnet publish tools/SeedDemo/SeedDemo.csproj \
    -c Release \
    -o /app/publish \
    /p:UseAppHost=false


# ---------- Runtime ----------
# Consola (no ASP.NET): imagen runtime base, más chica.
FROM mcr.microsoft.com/dotnet/runtime:10.0

WORKDIR /app

COPY --from=build /app/publish .

USER $APP_UID

ENTRYPOINT ["dotnet","SeedDemo.dll"]
