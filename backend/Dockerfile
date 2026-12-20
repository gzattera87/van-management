# syntax=docker/dockerfile:1
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Allestimenti.sln ./
COPY src/Allestimenti.Domain/*.csproj src/Allestimenti.Domain/
COPY src/Allestimenti.Infrastructure/*.csproj src/Allestimenti.Infrastructure/
COPY src/Allestimenti.Api/*.csproj src/Allestimenti.Api/
COPY tests/Allestimenti.Tests/*.csproj tests/Allestimenti.Tests/
RUN dotnet restore src/Allestimenti.Api/Allestimenti.Api.csproj -r linux-x64 -p:PublishReadyToRun=true
COPY src/ src/
RUN dotnet publish src/Allestimenti.Api/Allestimenti.Api.csproj -c Release -r linux-x64 \
    --self-contained false -p:PublishReadyToRun=true -o /app --no-restore

# Utente non root ($APP_UID, già presente nell'immagine). Ascolta su 8080 (Cloud Run).
FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble AS final
USER $APP_UID
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_HTTP_PORTS=8080 DOTNET_gcServer=0 DOTNET_TieredPGO=0
EXPOSE 8080
ENTRYPOINT ["dotnet", "Allestimenti.Api.dll"]
