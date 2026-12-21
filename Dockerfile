FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
COPY global.json dotnet-tools.json Directory.Build.props Directory.Packages.props CSharpBase.slnx ./
COPY Api/Api.csproj Api/
COPY Domain/Domain.csproj Domain/
COPY IoC/IoC.csproj IoC/
COPY Repository/Repository.csproj Repository/
RUN dotnet tool restore && dotnet restore CSharpBase.slnx
COPY . .
RUN dotnet publish Api/Api.csproj -c Release --no-restore -o /out -p:UseAppHost=false
RUN dotnet ef migrations bundle --project Repository --startup-project Api --configuration Release -o /out/efbundle

FROM mcr.microsoft.com/dotnet/aspnet:11.0
WORKDIR /app
COPY --from=build /out/ ./
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "Api.dll"]
