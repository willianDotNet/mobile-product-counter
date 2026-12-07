FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY src/CounterApi/CounterApi.csproj src/CounterApi/
RUN dotnet restore src/CounterApi/CounterApi.csproj

COPY src/CounterApi/ src/CounterApi/
RUN dotnet publish src/CounterApi/CounterApi.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "CounterApi.dll"]
