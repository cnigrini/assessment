FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source

COPY global.json Directory.Build.props Directory.Packages.props ./
COPY products ./products
COPY reference-data ./reference-data
COPY src ./src

RUN dotnet publish src/Annuities.Worker/Annuities.Worker.csproj --configuration Release --output /app

FROM mcr.microsoft.com/dotnet/runtime:10.0
WORKDIR /app
COPY --from=build /app .

ENTRYPOINT ["dotnet", "Annuities.Worker.dll"]
