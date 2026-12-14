# syntax=docker/dockerfile:1
# Imagem única multi-stage com três alvos: api, worker e migrator.
# Runtime "chiseled": sem shell nem gestor de pacotes, utilizador não-root (uid 1654).

FROM mcr.microsoft.com/dotnet/sdk:10.0-noble AS build
WORKDIR /src
ENV DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
COPY global.json Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/Previta.Domain/Previta.Domain.csproj src/Previta.Domain/
COPY src/Previta.Application/Previta.Application.csproj src/Previta.Application/
COPY src/Previta.Infrastructure/Previta.Infrastructure.csproj src/Previta.Infrastructure/
COPY src/Previta.Api/Previta.Api.csproj src/Previta.Api/
COPY src/Previta.Worker/Previta.Worker.csproj src/Previta.Worker/
COPY src/Previta.Migrator/Previta.Migrator.csproj src/Previta.Migrator/
RUN dotnet restore src/Previta.Api/Previta.Api.csproj \
 && dotnet restore src/Previta.Worker/Previta.Worker.csproj \
 && dotnet restore src/Previta.Migrator/Previta.Migrator.csproj
COPY src/ src/
RUN dotnet publish src/Previta.Api/Previta.Api.csproj -c Release --no-restore -o /out/api \
 && dotnet publish src/Previta.Worker/Previta.Worker.csproj -c Release --no-restore -o /out/worker \
 && dotnet publish src/Previta.Migrator/Previta.Migrator.csproj -c Release --no-restore -o /out/migrator \
 && mkdir -p /out/payment-proofs

FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled AS api
WORKDIR /app
COPY --from=build /out/api .
COPY --from=build --chown=1654:1654 /out/payment-proofs /var/lib/previta/payment-proofs
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER app
ENTRYPOINT ["dotnet", "Previta.Api.dll"]

FROM mcr.microsoft.com/dotnet/runtime:10.0-noble-chiseled AS worker
WORKDIR /app
COPY --from=build /out/worker .
USER app
ENTRYPOINT ["dotnet", "Previta.Worker.dll"]

FROM mcr.microsoft.com/dotnet/runtime:10.0-noble-chiseled AS migrator
WORKDIR /app
COPY --from=build /out/migrator .
USER app
ENTRYPOINT ["dotnet", "Previta.Migrator.dll"]
