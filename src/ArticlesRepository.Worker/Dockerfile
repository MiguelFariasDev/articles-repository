# Imagem do Worker.
# Rodar da raiz do repo:
#   docker build -f src/ArticlesRepository.Worker/Dockerfile -t articles-repository-worker .

# build
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Directory.Build.props ./
COPY src/ArticlesRepository.Domain/ArticlesRepository.Domain.csproj src/ArticlesRepository.Domain/
COPY src/ArticlesRepository.Application/ArticlesRepository.Application.csproj src/ArticlesRepository.Application/
COPY src/ArticlesRepository.Infrastructure/ArticlesRepository.Infrastructure.csproj src/ArticlesRepository.Infrastructure/
COPY src/ArticlesRepository.Worker/ArticlesRepository.Worker.csproj src/ArticlesRepository.Worker/
RUN dotnet restore src/ArticlesRepository.Worker/ArticlesRepository.Worker.csproj

COPY src/ArticlesRepository.Domain/ src/ArticlesRepository.Domain/
COPY src/ArticlesRepository.Application/ src/ArticlesRepository.Application/
COPY src/ArticlesRepository.Infrastructure/ src/ArticlesRepository.Infrastructure/
COPY src/ArticlesRepository.Worker/ src/ArticlesRepository.Worker/
RUN dotnet publish src/ArticlesRepository.Worker/ArticlesRepository.Worker.csproj \
    -c Release -o /app/publish --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/runtime:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .

ENV DOTNET_ENVIRONMENT=Production

USER $APP_UID

ENTRYPOINT ["dotnet", "ArticlesRepository.Worker.dll"]
