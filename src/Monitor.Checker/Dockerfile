FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
COPY src/Monitor.Contracts/*.csproj Monitor.Contracts/
COPY src/Monitor.Checker/*.csproj Monitor.Checker/
RUN dotnet restore Monitor.Checker/Monitor.Checker.csproj
COPY src/Monitor.Contracts/ Monitor.Contracts/
COPY src/Monitor.Checker/ Monitor.Checker/
RUN dotnet publish Monitor.Checker/Monitor.Checker.csproj -c Release -o /out --no-restore

FROM mcr.microsoft.com/dotnet/runtime:8.0 AS final
WORKDIR /app
COPY --from=build /out .
ENTRYPOINT ["dotnet", "Monitor.Checker.dll"]
