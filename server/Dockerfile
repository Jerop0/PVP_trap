# Compiles the game server from source. Used by deploy/install.sh; the folder of the whole project is the build context.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
ENV DOTNET_CLI_TELEMETRY_OPTOUT=1
COPY Assets/Scripts/Core/ Assets/Scripts/Core/
COPY server/Core/ server/Core/
COPY server/Api/ server/Api/
RUN dotnet publish server/Api -c Release -o /out

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /out .
USER $APP_UID
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "RuneTrap.Api.dll"]
