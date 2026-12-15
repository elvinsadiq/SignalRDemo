FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY SignalRApp/SignalRApp.Contracts/SignalRApp.Contracts.csproj SignalRApp/SignalRApp.Contracts/
COPY SignalRApp/BlazorServer/BlazorServer.csproj SignalRApp/BlazorServer/
RUN dotnet restore SignalRApp/BlazorServer/BlazorServer.csproj

COPY SignalRApp/SignalRApp.Contracts/ SignalRApp/SignalRApp.Contracts/
COPY SignalRApp/BlazorServer/ SignalRApp/BlazorServer/
RUN dotnet publish SignalRApp/BlazorServer/BlazorServer.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080

COPY --from=build /app/publish .
USER $APP_UID
ENTRYPOINT ["dotnet", "BlazorServer.dll"]
