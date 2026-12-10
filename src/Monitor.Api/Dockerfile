FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY src/Monitor.Api/*.csproj Monitor.Api/
RUN dotnet restore Monitor.Api/Monitor.Api.csproj
COPY src/Monitor.Api/ Monitor.Api/
RUN dotnet publish Monitor.Api/Monitor.Api.csproj -c Release -o /out --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
COPY --from=build /out .
EXPOSE 8080
ENTRYPOINT ["dotnet", "Monitor.Api.dll"]
