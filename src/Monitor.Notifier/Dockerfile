FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY src/Monitor.Contracts/*.csproj Monitor.Contracts/
COPY src/Monitor.Notifier/*.csproj Monitor.Notifier/
RUN dotnet restore Monitor.Notifier/Monitor.Notifier.csproj
COPY src/Monitor.Contracts/ Monitor.Contracts/
COPY src/Monitor.Notifier/ Monitor.Notifier/
RUN dotnet publish Monitor.Notifier/Monitor.Notifier.csproj -c Release -o /out --no-restore

FROM mcr.microsoft.com/dotnet/runtime:8.0 AS final
WORKDIR /app
COPY --from=build /out .
ENTRYPOINT ["dotnet", "Monitor.Notifier.dll"]
