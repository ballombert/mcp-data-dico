# Image de test : SDK .NET 10 + Node pour l'ensemble des tests (ADR-0013).
FROM mcr.microsoft.com/dotnet/sdk:10.0

RUN apt-get update \
    && apt-get install -y --no-install-recommends ca-certificates curl gnupg \
    && curl -fsSL https://deb.nodesource.com/setup_22.x | bash - \
    && apt-get install -y --no-install-recommends nodejs \
    && rm -rf /var/lib/apt/lists/*

WORKDIR /src

COPY src/DataDico.Web/package.json src/DataDico.Web/package-lock.json src/DataDico.Web/
RUN cd src/DataDico.Web && npm ci

COPY DataDico.slnx dotnet-tools.json ./
COPY src/DataDico/DataDico.csproj src/DataDico/
COPY tests/DataDico.Tests/DataDico.Tests.csproj tests/DataDico.Tests/
COPY tests/DataDico.IntegrationTests/DataDico.IntegrationTests.csproj tests/DataDico.IntegrationTests/
RUN dotnet restore DataDico.slnx

COPY . .
RUN cd src/DataDico.Web && npm run build && npm test \
    && cd /src && dotnet build DataDico.slnx -c Release -p:BuildWeb=false

CMD ["bash", "tests/run-all.sh"]
