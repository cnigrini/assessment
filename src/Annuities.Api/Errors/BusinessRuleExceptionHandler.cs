using Annuities.Application.Abstractions;
using Annuities.Domain.Common;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Annuities.Api.Errors;

// Turns a broken business rule into a 422 Problem Details response that names the rule.
public sealed class BusinessRuleExceptionHandler(IProblemDetailsService problemDetailsService) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        ProblemDetails? problem = exception switch
        {
            NotEligibleException notEligible => new ProblemDetails
            {
                Title = "Not eligible",
                Detail = notEligible.Message,
                Extensions = { ["errors"] = notEligible.FailedRules.Select(rule => new { code = rule.RuleName, message = rule.Message }) },
            },
            BusinessRuleException brokenRule => new ProblemDetails
            {
                Title = "Business rule broken",
                Detail = brokenRule.Message,
                Extensions = { ["code"] = brokenRule.Code },
            },
            _ => null,
        };

        if (problem is null)
        {
            return false;
        }

        problem.Status = StatusCodes.Status422UnprocessableEntity;
        httpContext.Response.StatusCode = StatusCodes.Status422UnprocessableEntity;

        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext { HttpContext = httpContext, ProblemDetails = problem });
    }
}
