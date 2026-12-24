# GitHub Actions publishes the program first and copies the result in here. Nothing is compiled in this image.
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY publish/ .
USER $APP_UID
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "RuneTrap.Api.dll"]
