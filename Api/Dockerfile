FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
COPY . .
RUN dotnet publish Api/Inventario.Api.csproj -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS final
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080
ENV INVENTARIO_DB_PATH=/app/data/inventario.db
EXPOSE 8080
VOLUME ["/app/data"]
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "Inventario.Api.dll"]
