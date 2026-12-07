# US-01 : verifie que l'executable linux-x64 publie demarre sans runtime .NET ni Node.
# Contexte de build prepare par scripts/verify-published.sh (binaire + check.sh).
FROM --platform=linux/amd64 debian:bookworm-slim
RUN apt-get update && apt-get install -y --no-install-recommends curl ca-certificates libicu72 \
    && rm -rf /var/lib/apt/lists/*
COPY datadico /opt/datadico/datadico
COPY check.sh /opt/datadico/check.sh
RUN test ! -e /usr/share/dotnet && ! command -v dotnet && ! command -v node
CMD ["bash", "/opt/datadico/check.sh"]
