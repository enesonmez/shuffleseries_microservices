using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.OpenApi;

namespace ShuffleSeries.Shared.Core.Web.Extensions;

public static class EndpointConventionExtensions
{
    /// <summary>
    /// Minimal API endpoint'leri için standart RFC 7807 401 Unauthorized, 403 Forbidden ve 500 Internal Server Error OpenAPI yanıt tiplerini ekler.
    /// </summary>
    public static RouteHandlerBuilder ProducesSecurityAndErrorProblems(this RouteHandlerBuilder builder)
    {
        return builder
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status500InternalServerError);
    }

    /// <summary>
    /// Shows an optional-looking query parameter as required in the OpenAPI schema. For parameters that are nullable in code
    /// so that the validator, not the framework, answers a missing value.
    /// </summary>
    public static RouteHandlerBuilder RequiresQueryParameter(this RouteHandlerBuilder builder, string name) =>
        builder.AddOpenApiOperationTransformer((operation, _, _) =>
        {
            foreach (var parameter in operation.Parameters?.OfType<OpenApiParameter>() ?? [])
            {
                parameter.Required |= string.Equals(parameter.Name, name, StringComparison.OrdinalIgnoreCase);
            }

            return Task.CompletedTask;
        });
}
