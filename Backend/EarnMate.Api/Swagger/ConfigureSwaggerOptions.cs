using Asp.Versioning.ApiExplorer;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace EarnMate.Api.Swagger;

/// <summary>
/// Creates one OpenAPI document per discovered API version (v1, v2, …).
/// </summary>
public sealed class ConfigureSwaggerOptions : IConfigureOptions<SwaggerGenOptions>
{
    private readonly IApiVersionDescriptionProvider _provider;

    public ConfigureSwaggerOptions(IApiVersionDescriptionProvider provider)
    {
        _provider = provider;
    }

    public void Configure(SwaggerGenOptions options)
    {
        foreach (var description in _provider.ApiVersionDescriptions)
        {
            options.SwaggerDoc(description.GroupName, CreateInfo(description));
        }
    }

    private static OpenApiInfo CreateInfo(ApiVersionDescription description)
    {
        var info = new OpenApiInfo
        {
            Title = "EarnMate API",
            Version = description.ApiVersion.ToString(),
            Description =
                "EarnMate Web API. URL versioning: /api/v{version}/… "
                + "Existing clients keep using /api/v1/…",
        };

        if (description.IsDeprecated)
        {
            info.Description += " This API version has been deprecated and will be retired.";
        }

        return info;
    }
}
