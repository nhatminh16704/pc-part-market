using FluentValidation;
using Microsoft.AspNetCore.Http;

namespace eShop.BuildingBlocks.Web.Validation;

/// <summary>
/// Endpoint filter that validates any non-null argument having a registered <see cref="IValidator{T}"/>.
/// </summary>
public sealed class ValidationFilter : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        foreach (var argument in context.Arguments)
        {
            if (argument is null)
            {
                continue;
            }

            var validatorType = typeof(IValidator<>).MakeGenericType(argument.GetType());
            if (context.HttpContext.RequestServices.GetService(validatorType) is IValidator validator)
            {
                var validationContext = new ValidationContext<object>(argument);
                var validationResult = await validator.ValidateAsync(validationContext, context.HttpContext.RequestAborted);
                if (!validationResult.IsValid)
                {
                    return TypedResults.ValidationProblem(validationResult.ToDictionary());
                }
            }
        }

        return await next(context);
    }
}

/// <summary>
/// Generic endpoint filter that validates the <typeparamref name="TRequest"/> argument using its registered <see cref="IValidator{T}"/>.
/// </summary>
public sealed class ValidationFilter<TRequest> : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var request = context.Arguments.OfType<TRequest>().FirstOrDefault();
        if (request is null)
        {
            return await next(context);
        }

        if (context.HttpContext.RequestServices.GetService(typeof(IValidator<TRequest>)) is IValidator<TRequest> validator)
        {
            var validationResult = await validator.ValidateAsync(request, context.HttpContext.RequestAborted);
            if (!validationResult.IsValid)
            {
                return TypedResults.ValidationProblem(validationResult.ToDictionary());
            }
        }

        return await next(context);
    }
}

