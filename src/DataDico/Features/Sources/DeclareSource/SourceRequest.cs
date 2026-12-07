namespace DataDico.Features.Sources.DeclareSource;

public sealed class SourceRequest
{
    public string? DisplayName { get; set; }
    public string? Description { get; set; }
    public string? Engine { get; set; }
    public string? Host { get; set; }
    public int? Port { get; set; }
    public string? Database { get; set; }
    public string? Username { get; set; }
    public string? SecretRef { get; set; }
    public bool? Encrypt { get; set; }
    public bool? TrustServerCertificate { get; set; }
}
