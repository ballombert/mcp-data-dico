using Microsoft.Extensions.Primitives;

namespace DataDico.Shared.Http;

public static class ETags
{
    public static bool TryReadIfMatch(HttpRequest request, out long version)
    {
        version = 0;
        if (!request.Headers.TryGetValue("If-Match", out StringValues values)
            || values.Count != 1)
            return false;
        var value = values[0];
        if (string.IsNullOrEmpty(value) || value == "*") return false;
        if (value!.Length < 3 || value[0] != '"' || value[^1] != '"') return false;
        return long.TryParse(value[1..^1], System.Globalization.NumberStyles.None,
            System.Globalization.CultureInfo.InvariantCulture, out version);
    }

    public static void SetETag(HttpResponse response, long version) =>
        response.Headers.ETag = $"\"{version}\"";
}
