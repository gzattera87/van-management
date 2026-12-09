# syntax=docker/dockerfile:1
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Rapportini.sln ./
COPY src/Rapportini.Domain/*.csproj src/Rapportini.Domain/
COPY src/Rapportini.Infrastructure/*.csproj src/Rapportini.Infrastructure/
COPY src/Rapportini.Api/*.csproj src/Rapportini.Api/
COPY tests/Rapportini.Tests/*.csproj tests/Rapportini.Tests/
RUN dotnet restore src/Rapportini.Api/Rapportini.Api.csproj -r linux-x64 -p:PublishReadyToRun=true
COPY src/ src/
RUN dotnet publish src/Rapportini.Api/Rapportini.Api.csproj -c Release -r linux-x64 \
    --self-contained false -p:PublishReadyToRun=true -o /app --no-restore

# Ubuntu noble (non chiseled): QuestPDF usa Skia nativo, che ha bisogno di fontconfig e di almeno un font di sistema.
# Utente non root ($APP_UID, già presente nell'immagine). Ascolta su 8080 (Cloud Run).
FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble AS final
RUN apt-get update \
    && apt-get install -y --no-install-recommends libfontconfig1 fonts-dejavu-core \
    && rm -rf /var/lib/apt/lists/*
USER $APP_UID
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_HTTP_PORTS=8080 DOTNET_gcServer=0 DOTNET_TieredPGO=0
EXPOSE 8080
ENTRYPOINT ["dotnet", "Rapportini.Api.dll"]
