FROM mcr.microsoft.com/dotnet/sdk:10.0.405 AS build
WORKDIR /src
COPY global.json ./
COPY Mnemo/Mnemo.Api.csproj Mnemo/
COPY Mnemo.Domain/Mnemo.Domain.csproj Mnemo.Domain/
COPY Mnemo.Application/Mnemo.Application.csproj Mnemo.Application/
COPY Mnemo.Infrastructure/Mnemo.Infrastructure.csproj Mnemo.Infrastructure/
RUN dotnet restore Mnemo/Mnemo.Api.csproj
COPY Mnemo/ Mnemo/
COPY Mnemo.Domain/ Mnemo.Domain/
COPY Mnemo.Application/ Mnemo.Application/
COPY Mnemo.Infrastructure/ Mnemo.Infrastructure/
RUN dotnet publish Mnemo/Mnemo.Api.csproj -c Release --no-restore -p:UseAppHost=false -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0.16 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "Mnemo.Api.dll"]
