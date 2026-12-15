FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY MesaVecina.csproj ./
RUN dotnet restore MesaVecina.csproj
COPY . ./
RUN dotnet publish MesaVecina.csproj -c Release --no-restore -o /out -p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=10000 \
    Mercado__RutaDatos=/tmp/mesa-vecina/mercado.json
EXPOSE 10000
COPY --from=build /out ./
USER $APP_UID
ENTRYPOINT ["dotnet", "MesaVecina.dll"]
