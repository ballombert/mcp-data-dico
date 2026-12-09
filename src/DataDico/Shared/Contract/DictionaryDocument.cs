namespace DataDico.Shared.Contract;

public class SourceAnnotation
{
    public string DescriptionStatus { get; set; } = "undocumented";
    public string? Description { get; set; }
}

public sealed class ObjectAnnotation : SourceAnnotation
{
    public string? Domain { get; set; }
    public bool IsIgnored { get; set; }
}

public sealed class ColumnAnnotation : SourceAnnotation
{
    public bool IsSensitive { get; set; }
    public List<EnumValueDocument> EnumValues { get; set; } = [];
}

public sealed class EnumValueDocument
{
    public string? Value { get; set; }
    public string? Label { get; set; }
}

public sealed class DictionaryRelation
{
    public string? Key { get; set; }
    public string? Name { get; set; }
    public string? Description { get; set; }
    public string? Status { get; set; }
    public RelationEndpoint? From { get; set; }
    public RelationEndpoint? To { get; set; }
    public List<RelationColumnPair>? ColumnPairs { get; set; }
}

public sealed class RelationEndpoint
{
    public string? Schema { get; set; }
    public string? Name { get; set; }
}

public sealed class RelationColumnPair
{
    public string? From { get; set; }
    public string? To { get; set; }
}
