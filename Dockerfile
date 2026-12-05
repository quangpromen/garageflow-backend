FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Restore dependencies using layer caching
COPY GarageFlow.sln ./
COPY src/GarageFlow.Domain/GarageFlow.Domain.csproj src/GarageFlow.Domain/
COPY src/GarageFlow.Application/GarageFlow.Application.csproj src/GarageFlow.Application/
COPY src/GarageFlow.Infrastructure/GarageFlow.Infrastructure.csproj src/GarageFlow.Infrastructure/
COPY src/GarageFlow.Api/GarageFlow.Api.csproj src/GarageFlow.Api/
RUN dotnet restore src/GarageFlow.Api/GarageFlow.Api.csproj

# Copy source and publish Release build (includes Assets/Fonts/*.ttf for QuestPDF)
COPY src/ src/
RUN dotnet publish src/GarageFlow.Api/GarageFlow.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl libfontconfig1 \
    && rm -rf /var/lib/apt/lists/*

WORKDIR /app
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

COPY --from=build /app/publish .

# Verify embedded Vietnamese TTF fonts for QuestPDF (AI-RULE-10)
RUN test -f /app/Assets/Fonts/Roboto-Regular.ttf && test -f /app/Assets/Fonts/Roboto-Bold.ttf

USER $APP_UID
ENTRYPOINT ["dotnet", "GarageFlow.Api.dll"]
