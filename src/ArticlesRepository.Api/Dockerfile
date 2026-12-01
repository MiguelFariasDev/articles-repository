# Imagem do backend (ASP.NET Core Web API).
# Build a partir da raiz do repositório:
#   docker build -f src/ArticlesRepository.Api/Dockerfile -t articles-repository-api .

# ---------- build ----------
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restaura primeiro só com os .csproj para aproveitar o cache de camadas.
COPY Directory.Build.props ./
COPY src/ArticlesRepository.Domain/ArticlesRepository.Domain.csproj src/ArticlesRepository.Domain/
COPY src/ArticlesRepository.Application/ArticlesRepository.Application.csproj src/ArticlesRepository.Application/
COPY src/ArticlesRepository.Infrastructure/ArticlesRepository.Infrastructure.csproj src/ArticlesRepository.Infrastructure/
COPY src/ArticlesRepository.Api/ArticlesRepository.Api.csproj src/ArticlesRepository.Api/
RUN dotnet restore src/ArticlesRepository.Api/ArticlesRepository.Api.csproj

COPY src/ArticlesRepository.Domain/ src/ArticlesRepository.Domain/
COPY src/ArticlesRepository.Application/ src/ArticlesRepository.Application/
COPY src/ArticlesRepository.Infrastructure/ src/ArticlesRepository.Infrastructure/
COPY src/ArticlesRepository.Api/ src/ArticlesRepository.Api/
RUN dotnet publish src/ArticlesRepository.Api/ArticlesRepository.Api.csproj \
    -c Release -o /app/publish --no-restore /p:UseAppHost=false

# ---------- runtime ----------
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime

# curl só para o HEALTHCHECK.
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*

WORKDIR /app
COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production
EXPOSE 8080

# Usuário sem privilégios que já vem na imagem oficial.
USER $APP_UID

HEALTHCHECK --interval=10s --timeout=3s --start-period=20s --retries=5 \
    CMD curl -fsS http://localhost:8080/health/live || exit 1

ENTRYPOINT ["dotnet", "ArticlesRepository.Api.dll"]
