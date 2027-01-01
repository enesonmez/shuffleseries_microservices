# syntax=docker/dockerfile:1
# Build context: repository root  ->  docker build -f ShuffleSeries.ShuffleEngine/ShuffleSeries.ShuffleEngine.Api/Dockerfile .

FROM mcr.microsoft.com/dotnet/sdk:10.0-noble AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src

# Solution-wide build rules first: the image is compiled under the same analyzers, NuGet audit gate
# and central package versions as CI.
COPY ["Directory.Build.props", "Directory.Packages.props", ".editorconfig", "./"]

# Project files only -> the restore layer is reused until a dependency changes.
COPY ["ShuffleSeries.ShuffleEngine/ShuffleSeries.ShuffleEngine.Api/ShuffleSeries.ShuffleEngine.Api.csproj", "ShuffleSeries.ShuffleEngine/ShuffleSeries.ShuffleEngine.Api/"]
COPY ["ShuffleSeries.Shared.Core/ShuffleSeries.Shared.Core.Web/ShuffleSeries.Shared.Core.Web.csproj", "ShuffleSeries.Shared.Core/ShuffleSeries.Shared.Core.Web/"]
COPY ["ShuffleSeries.Shared.Core/ShuffleSeries.Shared.Core.Application/ShuffleSeries.Shared.Core.Application.csproj", "ShuffleSeries.Shared.Core/ShuffleSeries.Shared.Core.Application/"]
COPY ["ShuffleSeries.Shared.Core/ShuffleSeries.Shared.Core.Domain/ShuffleSeries.Shared.Core.Domain.csproj", "ShuffleSeries.Shared.Core/ShuffleSeries.Shared.Core.Domain/"]
COPY ["ShuffleSeries.Shared.Core/ShuffleSeries.Shared.Core.Exceptions/ShuffleSeries.Shared.Core.Exceptions.csproj", "ShuffleSeries.Shared.Core/ShuffleSeries.Shared.Core.Exceptions/"]
COPY ["ShuffleSeries.ShuffleEngine/ShuffleSeries.ShuffleEngine.Application/ShuffleSeries.ShuffleEngine.Application.csproj", "ShuffleSeries.ShuffleEngine/ShuffleSeries.ShuffleEngine.Application/"]
COPY ["ShuffleSeries.ShuffleEngine/ShuffleSeries.ShuffleEngine.Domain/ShuffleSeries.ShuffleEngine.Domain.csproj", "ShuffleSeries.ShuffleEngine/ShuffleSeries.ShuffleEngine.Domain/"]
COPY ["ShuffleSeries.ShuffleEngine/ShuffleSeries.ShuffleEngine.Infrastructure/ShuffleSeries.ShuffleEngine.Infrastructure.csproj", "ShuffleSeries.ShuffleEngine/ShuffleSeries.ShuffleEngine.Infrastructure/"]
COPY ["ShuffleSeries.Shared.Core/ShuffleSeries.Shared.Core.Infrastructure/ShuffleSeries.Shared.Core.Infrastructure.csproj", "ShuffleSeries.Shared.Core/ShuffleSeries.Shared.Core.Infrastructure/"]
# Restore under the publish configuration: WolverineFx.RuntimeCompilation (Roslyn) is a Debug-only reference.
# NuGet's own package locks live in its scratch folder; keeping it on the shared mount makes parallel image builds wait for each other.
RUN --mount=type=cache,id=nuget,target=/root/.nuget/packages \
    NUGET_SCRATCH=/root/.nuget/packages/.scratch dotnet restore "ShuffleSeries.ShuffleEngine/ShuffleSeries.ShuffleEngine.Api/ShuffleSeries.ShuffleEngine.Api.csproj" -p:Configuration=$BUILD_CONFIGURATION

# Only the projects this service is built from (no test projects) -> test edits do not invalidate the layer.
COPY ["ShuffleSeries.Shared.Core/ShuffleSeries.Shared.Core.Application/", "ShuffleSeries.Shared.Core/ShuffleSeries.Shared.Core.Application/"]
COPY ["ShuffleSeries.Shared.Core/ShuffleSeries.Shared.Core.Domain/", "ShuffleSeries.Shared.Core/ShuffleSeries.Shared.Core.Domain/"]
COPY ["ShuffleSeries.Shared.Core/ShuffleSeries.Shared.Core.Exceptions/", "ShuffleSeries.Shared.Core/ShuffleSeries.Shared.Core.Exceptions/"]
COPY ["ShuffleSeries.Shared.Core/ShuffleSeries.Shared.Core.Infrastructure/", "ShuffleSeries.Shared.Core/ShuffleSeries.Shared.Core.Infrastructure/"]
COPY ["ShuffleSeries.Shared.Core/ShuffleSeries.Shared.Core.Web/", "ShuffleSeries.Shared.Core/ShuffleSeries.Shared.Core.Web/"]
COPY ["ShuffleSeries.ShuffleEngine/ShuffleSeries.ShuffleEngine.Api/", "ShuffleSeries.ShuffleEngine/ShuffleSeries.ShuffleEngine.Api/"]
COPY ["ShuffleSeries.ShuffleEngine/ShuffleSeries.ShuffleEngine.Application/", "ShuffleSeries.ShuffleEngine/ShuffleSeries.ShuffleEngine.Application/"]
COPY ["ShuffleSeries.ShuffleEngine/ShuffleSeries.ShuffleEngine.Domain/", "ShuffleSeries.ShuffleEngine/ShuffleSeries.ShuffleEngine.Domain/"]
COPY ["ShuffleSeries.ShuffleEngine/ShuffleSeries.ShuffleEngine.Infrastructure/", "ShuffleSeries.ShuffleEngine/ShuffleSeries.ShuffleEngine.Infrastructure/"]
RUN --mount=type=cache,id=nuget,target=/root/.nuget/packages \
    dotnet publish "ShuffleSeries.ShuffleEngine/ShuffleSeries.ShuffleEngine.Api/ShuffleSeries.ShuffleEngine.Api.csproj" \
      -c $BUILD_CONFIGURATION -o /app/publish --no-restore \
      -p:UseAppHost=false \
      -p:SatelliteResourceLanguages=en

# Chiseled Ubuntu: no shell, no package manager, non-root by default; "extra" keeps ICU and tzdata.
FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled-extra AS final
WORKDIR /app
EXPOSE 8080
COPY --from=build /app/publish .
USER $APP_UID
ENTRYPOINT ["dotnet", "ShuffleSeries.ShuffleEngine.Api.dll"]
