# Build
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY nuget.config FarcasterInspector.sln ./
COPY src/ src/
COPY tests/ tests/
COPY fixtures/ fixtures/
RUN dotnet publish src/FarcasterInspector/FarcasterInspector.csproj -c Release -o /out --no-self-contained

# Runtime
FROM mcr.microsoft.com/dotnet/runtime:8.0 AS final
WORKDIR /app
COPY --from=build /out/ ./
COPY fixtures/ ./fixtures/
ENV OP_RPC_URL=https://mainnet.optimism.io
ENTRYPOINT ["dotnet", "FarcasterInspector.dll"]
