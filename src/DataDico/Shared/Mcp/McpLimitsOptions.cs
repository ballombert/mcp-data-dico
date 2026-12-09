using System.ComponentModel.DataAnnotations;

namespace DataDico.Shared.Mcp;

public sealed class McpLimitsOptions
{
    [Range(1, 500)]
    public int DatasourcesPageSizeDefault { get; set; } = 50;

    [Range(1, 500)]
    public int DatasourcesPageSizeMax { get; set; } = 200;

    [Range(1, 500)]
    public int DatasourceSchemaNamesMax { get; set; } = 50;

    [Range(1, 200)]
    public int SearchPageSizeDefault { get; set; } = 20;

    [Range(1, 200)]
    public int SearchPageSizeMax { get; set; } = 50;

    [Range(1, 1000)]
    public int SearchQueryMaxLength { get; set; } = 200;

    [Range(1, 20)]
    public int SearchMaxTerms { get; set; } = 5;

    [Range(50, 2000)]
    public int SummaryMaxChars { get; set; } = 200;

    [Range(1, 50)]
    public int ContextMaxObjects { get; set; } = 10;

    [Range(10, 5000)]
    public int ContextMaxColumnsPerObject { get; set; } = 500;

    [Range(1, 1000)]
    public int ContextMaxEnumValuesPerColumn { get; set; } = 100;

    [Range(0, 500)]
    public int ContextMaxIncomingPerObject { get; set; } = 50;

    [Range(16384, 1048576)]
    public int ContextMaxResponseBytes { get; set; } = 131072;

    [Range(McpCursor.MaxLength, McpCursor.MaxLength)]
    public int CursorMaxLength { get; set; } = McpCursor.MaxLength;

    [Range(QualifiedName.MaxPartLength, QualifiedName.MaxPartLength)]
    public int NameMaxLength { get; set; } = QualifiedName.MaxPartLength;

    [Range(QualifiedName.MaxLength, QualifiedName.MaxLength)]
    public int QualifiedNameMaxLength { get; set; } = QualifiedName.MaxLength;
}
