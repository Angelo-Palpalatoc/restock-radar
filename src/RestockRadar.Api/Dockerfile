FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY Directory.Build.props ./
COPY RestockRadar.sln ./
COPY src/RestockRadar.Domain/RestockRadar.Domain.csproj src/RestockRadar.Domain/
COPY src/RestockRadar.Infrastructure/RestockRadar.Infrastructure.csproj src/RestockRadar.Infrastructure/
COPY src/RestockRadar.Api/RestockRadar.Api.csproj src/RestockRadar.Api/

RUN dotnet restore src/RestockRadar.Api/RestockRadar.Api.csproj

COPY src/ src/
RUN dotnet publish src/RestockRadar.Api/RestockRadar.Api.csproj -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
USER app

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

COPY --from=build /app/publish ./
ENTRYPOINT ["dotnet", "RestockRadar.Api.dll"]
