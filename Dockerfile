# 1. Giao diện web
FROM node:22-alpine AS web
WORKDIR /web
COPY web/package.json web/package-lock.json ./
RUN npm ci --no-audit --no-fund
COPY web/ ./
RUN npm run build

# 2. Máy chủ
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/Resort.Api/Resort.Api.csproj Resort.Api/
RUN dotnet restore Resort.Api/Resort.Api.csproj
COPY src/Resort.Api/ Resort.Api/
COPY --from=web /web/dist Resort.Api/wwwroot/
RUN dotnet publish Resort.Api/Resort.Api.csproj -c Release -o /app --no-restore

# 3. Bản chạy
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app ./
RUN mkdir -p /data/files && chown -R $APP_UID /data
USER $APP_UID
ENV ASPNETCORE_HTTP_PORTS=8080 Storage__Path=/data/files
EXPOSE 8080
ENTRYPOINT ["dotnet", "Resort.Api.dll"]
