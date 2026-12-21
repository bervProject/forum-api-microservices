FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /app
COPY . .
RUN dotnet publish ThreadService/ThreadService.csproj -c Release -o published

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/published .
ENTRYPOINT [ "dotnet", "ThreadService.dll" ]
