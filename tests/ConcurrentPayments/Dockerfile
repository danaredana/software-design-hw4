FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Directory.Build.props .
COPY Contracts/ Contracts/
COPY Messaging/ Messaging/
COPY Payments/ Payments/
COPY tests/ConcurrentPayments/ tests/ConcurrentPayments/
RUN dotnet publish tests/ConcurrentPayments -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
ENTRYPOINT ["dotnet", "ConcurrentPayments.dll"]
