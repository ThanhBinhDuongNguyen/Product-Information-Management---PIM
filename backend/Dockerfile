FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY PIM.Api/PIM.Api.csproj PIM.Api/
COPY PIM.Application/PIM.Application.csproj PIM.Application/
COPY PIM.Domain/PIM.Domain.csproj PIM.Domain/
COPY PIM.Infrastructure/PIM.Infrastructure.csproj PIM.Infrastructure/
RUN dotnet restore PIM.Api/PIM.Api.csproj
COPY . .
RUN dotnet publish PIM.Api/PIM.Api.csproj --no-restore -c Release -o /out

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080 ConnectionStrings__PimDb="Data Source=/app/data/pim.db"
COPY --from=build /out ./
RUN mkdir -p /app/data && chown app:app /app/data
USER $APP_UID
ENV HOME=/app/data
EXPOSE 8080
ENTRYPOINT ["dotnet", "PIM.Api.dll"]
