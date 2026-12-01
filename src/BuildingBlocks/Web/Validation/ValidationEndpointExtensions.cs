using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace eShop.BuildingBlocks.Web.Validation;

public static class ValidationEndpointExtensions
{
    /// <summary>
    /// Adds automatic FluentValidation for all endpoints in this route group.
    /// </summary>
    public static RouteGroupBuilder WithValidation(this RouteGroupBuilder group)
        => group.AddEndpointFilter<ValidationFilter>();

    /// <summary>
    /// Adds automatic FluentValidation for this endpoint.
    /// </summary>
    public static RouteHandlerBuilder WithValidation(this RouteHandlerBuilder builder)
        => builder.AddEndpointFilter<ValidationFilter>();

    /// <summary>
    /// Adds automatic FluentValidation for <typeparamref name="TRequest"/> and documents a 400 validation problem response.
    /// </summary>
    public static RouteHandlerBuilder WithValidation<TRequest>(this RouteHandlerBuilder builder)
        => builder.AddEndpointFilter<ValidationFilter<TRequest>>()
                  .ProducesValidationProblem();
}

