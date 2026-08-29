FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
USER $APP_UID
WORKDIR /app
EXPOSE 8080
EXPOSE 8081

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src

COPY ["src/CineCatalog.Domain/CineCatalog.Domain.csproj", "src/CineCatalog.Domain/"]
COPY ["src/CineCatalog.Application/CineCatalog.Application.csproj", "src/CineCatalog.Application/"]
COPY ["src/CineCatalog.Infrastructure/CineCatalog.Infrastructure.csproj", "src/CineCatalog.Infrastructure/"]
COPY ["CineCatalog API/CineCatalog API.csproj", "CineCatalog API/"]
RUN dotnet restore "./CineCatalog API/CineCatalog API.csproj"

COPY . .
WORKDIR "/src/CineCatalog API"
RUN dotnet build "./CineCatalog API.csproj" -c $BUILD_CONFIGURATION -o /app/build --no-restore

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "./CineCatalog API.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false --no-restore

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "CineCatalog API.dll"]
