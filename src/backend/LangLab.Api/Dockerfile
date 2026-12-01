FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
COPY nuget.config ./
COPY src/backend/ ./src/backend/
RUN dotnet restore src/backend/LangLab.Api/LangLab.Api.csproj
RUN dotnet publish src/backend/LangLab.Api/LangLab.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS runtime
WORKDIR /app
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080
COPY --from=build /app/publish ./
ENTRYPOINT ["dotnet", "LangLab.Api.dll"]
