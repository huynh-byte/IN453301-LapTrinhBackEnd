# syntax=docker/dockerfile:1
# TODO(bt04-1.1): multi-stage image for the API in src/ (build context = this folder).
#
# Stage 1 "build" (FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build):
#   - WORKDIR /src
#   - COPY only src/EduHub.MiniApi.csproj, then RUN dotnet restore   (layer cache: restore only when packages change)
#   - COPY the rest of src/, then RUN dotnet publish ... -c Release -o /app/publish --no-restore
#
# Stage 2 (FROM mcr.microsoft.com/dotnet/aspnet:10.0):
#   - WORKDIR /app, COPY --from=build /app/publish .
#   - EXPOSE 8080
#   - USER $APP_UID                     (the image ships a non-root user; do not run as root)
#   - ENTRYPOINT ["dotnet", "EduHub.MiniApi.dll"]
#   - no password or connection string in this file: compose passes them at run time

# ---- Stage 1: build ---------------------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Chỉ copy .csproj rồi restore trước: khi chỉ sửa code (không đổi package) Docker dùng lại layer cache
COPY src/EduHub.MiniApi.csproj src/
RUN dotnet restore src/EduHub.MiniApi.csproj

# Copy phần còn lại và publish bản Release
COPY src/ src/
RUN dotnet publish src/EduHub.MiniApi.csproj -c Release -o /app/publish --no-restore

# ---- Stage 2: runtime (chỉ có ASP.NET Core runtime, không có SDK) ---------------------------------
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app/publish .

# Image aspnet:10.0 mặc định nghe cổng 8080 (ASPNETCORE_HTTP_PORTS=8080)
EXPOSE 8080

# Chạy bằng user không phải root có sẵn trong image
USER $APP_UID

# Không có mật khẩu hay connection string ở đây: compose truyền vào lúc chạy
ENTRYPOINT ["dotnet", "EduHub.MiniApi.dll"]
