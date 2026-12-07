# syntax=docker/dockerfile:1
# ch3c-T5: multi-stage Dockerfile for EduHub.Api (.NET 10). Build context = this folder (the solution root).
#
# TODO(ch3c-T5): Stage 1, "build" (FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build)
#   - WORKDIR /src
#   - COPY only src/EduHub.Api/EduHub.Api.csproj first, then `dotnet restore` (this layer is cached until a package changes)
#   - COPY the rest of src/EduHub.Api/, then `dotnet publish -c Release -o /app/publish --no-restore`
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/EduHub.Api/EduHub.Api.csproj src/EduHub.Api/
RUN dotnet restore src/EduHub.Api/EduHub.Api.csproj
COPY src/EduHub.Api/ src/EduHub.Api/
RUN dotnet publish src/EduHub.Api/EduHub.Api.csproj -c Release -o /app/publish --no-restore
#
# TODO(ch3c-T5): Stage 2, "final" (FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final)
#   - WORKDIR /app and COPY --from=build /app/publish .
#   - ENV ASPNETCORE_URLS=http://+:8080 and EXPOSE 8080
#       (launchSettings.json gives 5082 to dotnet run only and is not published; inside a container the app must listen on 8080)
#   - USER $APP_UID so the app does not run as root
#   - ENTRYPOINT ["dotnet", "EduHub.Api.dll"]
#   - NO password or connection string in this file: configuration arrives as environment variables at run time.
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "EduHub.Api.dll"]
