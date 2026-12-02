using Iats.Modules.Assets.Application;

namespace Iats.Modules.Assets.Api.Validation;

public static class CreateAssetRequestValidator
{
    public static IReadOnlyDictionary<string, string[]>? Validate(CreateAssetRequest request)
    {
        var errors = new Dictionary<string, string[]>();

        if (string.IsNullOrWhiteSpace(request.Name))
            errors["name"] = ["Name is required."];
        else if (request.Name.Length > 200)
            errors["name"] = ["Name must be 200 characters or fewer."];

        return errors.Count == 0 ? null : errors;
    }
}
