FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY ["QuanLyBuuGui.Api/QuanLyBuuGui.Api.csproj", "QuanLyBuuGui.Api/"]
COPY ["DuLieuChung/DuLieuChung.csproj", "DuLieuChung/"]
RUN dotnet restore "QuanLyBuuGui.Api/QuanLyBuuGui.Api.csproj"

COPY . .
RUN dotnet publish "QuanLyBuuGui.Api/QuanLyBuuGui.Api.csproj" \
    --configuration Release \
    --output /app/publish \
    --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
EXPOSE 8080
ENV ASPNETCORE_HTTP_PORTS=8080
COPY --from=build /app/publish .
USER $APP_UID
ENTRYPOINT ["dotnet", "QuanLyBuuGui.Api.dll"]
