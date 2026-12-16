FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY backend.slnx ./
COPY WeddingManager.Domain/WeddingManager.Domain.csproj WeddingManager.Domain/
COPY WeddingManager.Application/WeddingManager.Application.csproj WeddingManager.Application/
COPY WeddingManager.Infraestructure/WeddingManager.Infraestructure.csproj WeddingManager.Infraestructure/
COPY WeddingManager.Api/WeddingManager.Api.csproj WeddingManager.Api/
RUN dotnet restore WeddingManager.Api/WeddingManager.Api.csproj

COPY . .
RUN dotnet publish WeddingManager.Api/WeddingManager.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

COPY --from=build /app/publish .
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER $APP_UID

ENTRYPOINT ["dotnet", "WeddingManager.Api.dll"]
