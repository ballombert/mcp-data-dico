# Shared/Security - US-35 (transverse)

Garde des requetes : client loopback uniquement, en-tete Host local, origine identique et en-tete `X-DataDico-Request: 1` pour les ecritures.

## Documentation

- US-35 story : [us.md](../../../../docs/slices/R1/US-35-proteger-configuration/us.md)
- US-35 spec technique : [spec-technique.md](../../../../docs/slices/R1/US-35-proteger-configuration/spec-technique.md)
- US-35 index slice : [README.md](../../../../docs/slices/R1/US-35-proteger-configuration/README.md)

## Tests

- [DataDico.Tests/Security/LocalRequestGuardTests.cs](../../../../tests/DataDico.Tests/Security/LocalRequestGuardTests.cs)
- [DataDico.Tests/Security/SecretLeakTests.cs](../../../../tests/DataDico.Tests/Security/SecretLeakTests.cs)
