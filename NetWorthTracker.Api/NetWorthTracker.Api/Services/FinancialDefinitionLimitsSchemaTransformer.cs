using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using NetWorthTracker.Api.Models;
using NetWorthTracker.Domain.FinancialDefinitions.Models;

namespace NetWorthTracker.Api.Services;

/// <summary>Publishes the domain's text length limits in the request schemas without duplicating them as attributes.</summary>
public sealed class FinancialDefinitionLimitsSchemaTransformer : IOpenApiSchemaTransformer
{
    public Task TransformAsync(
        OpenApiSchema schema, OpenApiSchemaTransformerContext context, CancellationToken cancellationToken)
    {
        var type = context.JsonTypeInfo.Type;
        if (type == typeof(CreateFinancialDefinitionRequest) || type == typeof(UpdateFinancialDefinitionRequest))
        {
            SetMaxLength(schema, "name", FinancialDefinition.NameMaxLength);
            SetMaxLength(schema, "notes", FinancialDefinition.NotesMaxLength);
        }

        return Task.CompletedTask;
    }

    private static void SetMaxLength(OpenApiSchema schema, string property, int maxLength)
    {
        if (schema.Properties?.TryGetValue(property, out var propertySchema) == true
            && propertySchema is OpenApiSchema propertyDefinition)
        {
            propertyDefinition.MaxLength = maxLength;
        }
    }
}
