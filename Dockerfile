# Этап 1: Сборка приложения
FROM mcr.microsoft.com/dotnet/sdk:8.0  AS build
WORKDIR /src

# Копируем .sln и все .csproj для корректного restore
COPY ["SlidesViewer.sln", ""]
COPY ["SlidesViewer.Host/SlidesViewer.Host.csproj", "SlidesViewer.Host/"]
COPY ["SlidesViewer.Host.Contracts/SlidesViewer.Host.Contracts.csproj", "SlidesViewer.Host.Contracts/"]
COPY ["SlidesViewer.FilmAnalyzer/SlidesViewer.FilmAnalyzer.csproj", "SlidesViewer.FilmAnalyzer/"]
COPY ["SlidesViewer.CorrectionWorker.Contracts/SlidesViewer.CorrectionWorker.Contracts.csproj", "SlidesViewer.CorrectionWorker.Contracts/"]
COPY ["SlidesViewer.CorrectionWorker.Host/SlidesViewer.CorrectionWorker.Host.csproj", "SlidesViewer.CorrectionWorker.Host/"]
COPY ["SlidesViewer.Web/SlidesViewer.Web.csproj", "SlidesViewer.Web/"]

# Копируем весь остальной код решения
COPY . .

# Собираем и публикуем SlidesViewer.Host
WORKDIR "/src/SlidesViewer.Host"
RUN dotnet publish "SlidesViewer.Host.csproj" -c Release -o /app/publish /p:UseAppHost=false

# Этап 2: Финальный образ для запуска
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
COPY --from=build /app/publish .

EXPOSE 8080
ENTRYPOINT ["dotnet", "SlidesViewer.Host.dll"]
