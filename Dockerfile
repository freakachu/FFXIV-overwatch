# Home server only. The Dalamud plugin is not copied or built.
# Ubuntu 24.04 (noble) images for .NET 10.

FROM mcr.microsoft.com/dotnet/sdk:10.0-noble AS build
WORKDIR /src
COPY src/ChildSafety.Core/ChildSafety.Core.csproj ChildSafety.Core/
COPY src/ChildSafety.Server/ChildSafety.Server.csproj ChildSafety.Server/
RUN dotnet restore ChildSafety.Server/ChildSafety.Server.csproj
COPY src/ChildSafety.Core/ ChildSafety.Core/
COPY src/ChildSafety.Server/ ChildSafety.Server/
RUN dotnet publish ChildSafety.Server/ChildSafety.Server.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble
WORKDIR /app
COPY --from=build /app .
RUN mkdir -p /data && chown app:app /data
USER app
ENV CHILD_SAFETY_DATA=/data
VOLUME /data
ENTRYPOINT ["dotnet", "ChildSafety.Server.dll"]
