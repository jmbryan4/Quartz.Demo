FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
COPY Directory.Build.props global.json ./
COPY src/Quartz.Demo.Jobs/Quartz.Demo.Jobs.csproj src/Quartz.Demo.Jobs/
COPY src/Quartz.Demo.App/Quartz.Demo.App.csproj src/Quartz.Demo.App/
RUN dotnet restore src/Quartz.Demo.App/Quartz.Demo.App.csproj
COPY src/ src/
RUN dotnet publish src/Quartz.Demo.App/Quartz.Demo.App.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:11.0
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "Quartz.Demo.App.dll"]
