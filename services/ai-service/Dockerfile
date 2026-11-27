# ---------- Build ----------
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build

WORKDIR /src

COPY . .

RUN dotnet restore services/ai-service/src/AiService.Api/AiService.Api.csproj

RUN dotnet publish services/ai-service/src/AiService.Api/AiService.Api.csproj \
    -c Release \
    -o /app/publish \
    /p:UseAppHost=false


# ---------- Migrations ----------
# EF Core migrations bundle: ejecutable autocontenido con las migraciones
# del servicio (incluye CREATE EXTENSION vector de pgvector). Lo corre el
# Job de migracion de Kubernetes (infrastructure/kubernetes) antes de la API.
FROM build AS migrations
RUN dotnet tool restore && \
    dotnet ef migrations bundle \
        --project services/ai-service/src/AiService.Infrastructure/AiService.Infrastructure.csproj \
        --startup-project services/ai-service/src/AiService.Api/AiService.Api.csproj \
        -r linux-x64 --self-contained -o /app/migrate


# ---------- Runtime ----------
FROM mcr.microsoft.com/dotnet/aspnet:10.0

WORKDIR /app

COPY --from=build /app/publish .
COPY --from=migrations /app/migrate .

RUN mkdir -p /app/logs && chown -R $APP_UID:$APP_UID /app

USER $APP_UID

EXPOSE 8080

ENTRYPOINT ["dotnet","AiService.Api.dll"]
