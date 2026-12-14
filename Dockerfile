# syntax=docker/dockerfile:1
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY . .
# The mounted cache keeps the NuGet packages between builds; the cache itself is disposable.
RUN --mount=type=cache,target=/root/.nuget/packages \
    dotnet publish src/Slgtr/Slgtr/Slgtr.csproj -c Release -o /app /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app

# Railway injects PORT and the app reads it; the address must be 0.0.0.0 to be reachable from the proxy.
# Workstation GC keeps the resident memory inside the 0.5 GB limit of the free plan.
ENV ASPNETCORE_URLS=http://+:8080 \
    DOTNET_gcServer=0 \
    ASPNETCORE_ENVIRONMENT=Production

COPY --from=build /app .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Slgtr.dll"]
