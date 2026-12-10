FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY src/Monitor.Contracts/*.csproj Monitor.Contracts/
COPY src/Monitor.StateEngine/*.csproj Monitor.StateEngine/
RUN dotnet restore Monitor.StateEngine/Monitor.StateEngine.csproj
COPY src/Monitor.Contracts/ Monitor.Contracts/
COPY src/Monitor.StateEngine/ Monitor.StateEngine/
RUN dotnet publish Monitor.StateEngine/Monitor.StateEngine.csproj -c Release -o /out --no-restore

FROM mcr.microsoft.com/dotnet/runtime:8.0 AS final
WORKDIR /app
COPY --from=build /out .
ENTRYPOINT ["dotnet", "Monitor.StateEngine.dll"]
