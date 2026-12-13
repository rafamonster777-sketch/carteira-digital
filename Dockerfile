# ---- build ----
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY src/CarteiraDigital.Api/CarteiraDigital.Api.csproj src/CarteiraDigital.Api/
RUN dotnet restore src/CarteiraDigital.Api/CarteiraDigital.Api.csproj

COPY src/ src/
RUN dotnet publish src/CarteiraDigital.Api/CarteiraDigital.Api.csproj -c Release -o /app --no-restore

# ---- runtime ----
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app .

# Roda como usuário sem privilégios (já existe na imagem oficial).
USER $APP_UID
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080

ENTRYPOINT ["dotnet", "CarteiraDigital.Api.dll"]
