FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY . .
RUN dotnet publish src/Slgtr/Slgtr/Slgtr.csproj -c Release -o /app /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
# Railway injects PORT and the app reads it; the address must be 0.0.0.0 to be reachable from the proxy.
# Workstation GC keeps the resident memory far below the 0.5 GB limit of the free plan.
ENV ASPNETCORE_URLS=http://+:8080 \
    DOTNET_gcServer=0 \
    ASPNETCORE_ENVIRONMENT=Production
COPY --from=build /app .
# The unprivileged app user of the .NET base images (APP_UID=1654).
USER 1654
EXPOSE 8080
ENTRYPOINT ["dotnet", "Slgtr.dll"]
