namespace DataDico.Shared.Catalog.Annotations;

public static class DescriptionStatus
{
    public const string Undocumented = "undocumented";
    public const string Documented = "documented";
    public const string Cleared = "cleared";

    public static bool IsValid(string? value) =>
        value is Undocumented or Documented or Cleared;
}
