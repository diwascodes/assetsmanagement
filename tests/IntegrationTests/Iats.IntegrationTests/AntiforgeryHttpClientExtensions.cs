using System.Text.RegularExpressions;

namespace Iats.IntegrationTests;

public static partial class AntiforgeryHttpClientExtensions
{
    public static async Task<string> GetAntiforgeryTokenAsync(this HttpClient client, string pageUrl)
    {
        var html = await client.GetStringAsync(pageUrl);

        var tagMatch = AntiforgeryInputTagRegex().Match(html);
        if (!tagMatch.Success)
            throw new InvalidOperationException($"Could not find an antiforgery input on '{pageUrl}'.");

        var valueMatch = ValueAttributeRegex().Match(tagMatch.Value);
        if (!valueMatch.Success)
            throw new InvalidOperationException($"Could not find a value attribute on the antiforgery input from '{pageUrl}'.");

        return valueMatch.Groups[1].Value;
    }

    [GeneratedRegex("<input[^>]*__RequestVerificationToken[^>]*>")]
    private static partial Regex AntiforgeryInputTagRegex();

    [GeneratedRegex("value=\"([^\"]*)\"")]
    private static partial Regex ValueAttributeRegex();
}
