# See https://aka.ms/customizecontainer to learn how to customize your debug container.

# Runtime base (also used by Visual Studio "fast mode" debugging)
FROM mcr.microsoft.com/dotnet/aspnet:10.0@sha256:db6fcdd710c211641d62440426fc18c60a374901a3d50a9861efb033d09dfd5c AS base
RUN apt-get update \
 && apt-get install -y --no-install-recommends --only-upgrade login passwd \
 && rm -rf /var/lib/apt/lists/*
USER $APP_UID
WORKDIR /app
EXPOSE 8080

# Build + publish
FROM mcr.microsoft.com/dotnet/sdk:10.0@sha256:90e7fd8e883c907d946b623372587fbca8c4f89e10823881f38409610c907fde AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY ["CEX-DEX-Parser/CEX-DEX-Parser.csproj", "CEX-DEX-Parser/"]
RUN dotnet restore "./CEX-DEX-Parser/CEX-DEX-Parser.csproj"
COPY . .
WORKDIR "/src/CEX-DEX-Parser"

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "./CEX-DEX-Parser.csproj" -c $BUILD_CONFIGURATION -o /app/publish --no-restore /p:UseAppHost=false

# Final image
FROM base AS final
WORKDIR /app
ENV ASPNETCORE_ENVIRONMENT=Production
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "CEX-DEX-Parser.dll"]