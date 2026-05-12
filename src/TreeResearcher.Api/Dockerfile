FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS base
WORKDIR /app
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080

FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src

COPY ["src/TreeResearcher.Api/TreeResearcher.Api.csproj", "src/TreeResearcher.Api/"]
COPY ["src/TreeResearcher.Domain/TreeResearcher.Domain.csproj", "src/TreeResearcher.Domain/"]
COPY ["src/TreeResearcher.Data/TreeResearcher.Data.csproj", "src/TreeResearcher.Data/"]
COPY ["src/TreeResearcher.Services/TreeResearcher.Services.csproj", "src/TreeResearcher.Services/"]

RUN dotnet restore "src/TreeResearcher.Api/TreeResearcher.Api.csproj"

COPY . .
WORKDIR "/src/src/TreeResearcher.Api"
RUN dotnet build "TreeResearcher.Api.csproj" -c $BUILD_CONFIGURATION -r linux-x64 --no-self-contained -o /app/build

FROM build AS publish
RUN dotnet publish "TreeResearcher.Api.csproj" -c $BUILD_CONFIGURATION -r linux-x64 --no-self-contained -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .

# Create non-root user for security
RUN adduser --disabled-password --gecos '' appuser && chown -R appuser /app
USER appuser

ENTRYPOINT ["dotnet", "TreeResearcher.Api.dll"]
