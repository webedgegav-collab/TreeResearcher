FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS base
WORKDIR /app
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080

FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src

COPY ["src/TreeResearcher.Web/TreeResearcher.Web.csproj", "src/TreeResearcher.Web/"]
COPY ["src/TreeResearcher.Domain/TreeResearcher.Domain.csproj", "src/TreeResearcher.Domain/"]

RUN dotnet restore "src/TreeResearcher.Web/TreeResearcher.Web.csproj"

COPY . .
WORKDIR "/src/src/TreeResearcher.Web"
RUN dotnet build "TreeResearcher.Web.csproj" -c $BUILD_CONFIGURATION -o /app/build

FROM build AS publish
RUN dotnet publish "TreeResearcher.Web.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .

RUN adduser --disabled-password --gecos '' appuser \
    && mkdir -p /app/keys \
    && chown -R appuser /app
USER appuser

ENTRYPOINT ["dotnet", "TreeResearcher.Web.dll"]
