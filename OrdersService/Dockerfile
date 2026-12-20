FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY Directory.Build.props ./
COPY Contracts/Contracts.csproj Contracts/
COPY Messaging/Messaging.csproj Messaging/
COPY OrdersService/OrdersService.csproj OrdersService/
RUN dotnet restore OrdersService/OrdersService.csproj
COPY Contracts/ Contracts/
COPY Messaging/ Messaging/
COPY OrdersService/ OrdersService/
RUN dotnet publish OrdersService/OrdersService.csproj -c Release --no-restore -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "OrdersService.dll"]
