# Shared/Secrets - US-35 (transverse)

Resolution des secrets par reference : variable `DATADICO_SECRET_<REF>` puis `secrets.json` en droits 600 ; refus d'un magasin lisible par d'autres.

## Documentation

- US-35 story : [us.md](../../../../docs/slices/R1/US-35-proteger-configuration/us.md)
- US-35 spec technique : [spec-technique.md](../../../../docs/slices/R1/US-35-proteger-configuration/spec-technique.md)
- US-35 index slice : [README.md](../../../../docs/slices/R1/US-35-proteger-configuration/README.md)

## Tests

- [DataDico.Tests/Shared/SharedUnitTests.cs](../../../../tests/DataDico.Tests/Shared/SharedUnitTests.cs) (SecretResolverTests)
- [DataDico.Tests/Security/SecretLeakTests.cs](../../../../tests/DataDico.Tests/Security/SecretLeakTests.cs)
