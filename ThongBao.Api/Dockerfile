FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY ["ThongBao.Api/ThongBao.Api.csproj", "ThongBao.Api/"]
COPY ["DuLieuChung/DuLieuChung.csproj", "DuLieuChung/"]
RUN dotnet restore "ThongBao.Api/ThongBao.Api.csproj"

COPY . .
RUN dotnet publish "ThongBao.Api/ThongBao.Api.csproj" \
    --configuration Release \
    --output /app/publish \
    --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
EXPOSE 8080
ENV ASPNETCORE_HTTP_PORTS=8080
COPY --from=build /app/publish .
RUN mkdir -p /app/data && chown -R $APP_UID:$APP_UID /app/data
USER $APP_UID
ENTRYPOINT ["dotnet", "ThongBao.Api.dll"]
