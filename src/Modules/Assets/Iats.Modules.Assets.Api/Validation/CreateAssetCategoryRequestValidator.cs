using Iats.Modules.Assets.Application;

namespace Iats.Modules.Assets.Api.Validation;

public static class CreateAssetCategoryRequestValidator
{
    public static IReadOnlyDictionary<string, string[]>? Validate(CreateAssetCategoryRequest request)
    {
        var errors = new Dictionary<string, string[]>();

        if (string.IsNullOrWhiteSpace(request.Code))
            errors["code"] = ["Code is required."];
        else if (request.Code.Trim().Length > 50)
            errors["code"] = ["Code must be 50 characters or fewer."];

        if (string.IsNullOrWhiteSpace(request.Name))
            errors["name"] = ["Name is required."];
        else if (request.Name.Trim().Length > 200)
            errors["name"] = ["Name must be 200 characters or fewer."];

        if (request.Description is not null && request.Description.Length > 1000)
            errors["description"] = ["Description must be 1000 characters or fewer."];

        return errors.Count == 0 ? null : errors;
    }
}
