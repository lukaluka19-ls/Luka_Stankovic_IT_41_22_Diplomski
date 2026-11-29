using Igraonica.Domain.Exceptions;
using Microsoft.AspNetCore.Mvc;

namespace Igraonica.WebAPI.Middleware;

// Sve greske se obradjuju ovde, a odgovor se vraca u formatu RFC 7807 (ProblemDetails).
public class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;

    public ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (DomainException ex)
        {
            await WriteProblemAsync(context, MapStatusCode(ex), ex.Message, ex.ErrorCode);
        }
        catch (Exception ex) when (!context.RequestAborted.IsCancellationRequested)
        {
            // Korisniku ne vracamo tehnicke detalje, oni ostaju samo u dnevniku.
            _logger.LogError(ex, "Neocekivana greska: {Path}", context.Request.Path);

            await WriteProblemAsync(context, StatusCodes.Status500InternalServerError,
                "Doslo je do neocekivane greske. Molimo pokusajte ponovo.", "INTERNAL_ERROR");
        }
    }

    private static int MapStatusCode(DomainException ex) => ex switch
    {
        CapacityExceededException => StatusCodes.Status409Conflict,
        TimeSlotUnavailableException => StatusCodes.Status409Conflict,
        ConcurrencyConflictException => StatusCodes.Status409Conflict,
        InvalidStateTransitionException => StatusCodes.Status409Conflict,
        DuplicateEmailException => StatusCodes.Status409Conflict,
        EmailNotVerifiedException => StatusCodes.Status403Forbidden,
        ForbiddenException => StatusCodes.Status403Forbidden,
        EntityNotFoundException => StatusCodes.Status404NotFound,
        InvalidCredentialsException => StatusCodes.Status401Unauthorized,
        InvalidTokenException => StatusCodes.Status401Unauthorized,
        _ => StatusCodes.Status400BadRequest,
    };

    public static async Task WriteProblemAsync(HttpContext context, int statusCode, string detail, string errorCode)
    {
        if (context.Response.HasStarted)
            return;

        context.Response.Clear();
        context.Response.StatusCode = statusCode;

        var problem = new ProblemDetails
        {
            Status = statusCode,
            Title = ReasonPhrase(statusCode),
            Detail = detail,
            Type = $"https://igraonica.rs/errors/{errorCode.ToLowerInvariant()}",
            Instance = context.Request.Path,
        };
        problem.Extensions["errorCode"] = errorCode;

        await context.Response.WriteAsJsonAsync(problem, options: null, contentType: "application/problem+json");
    }

    private static string ReasonPhrase(int statusCode) => statusCode switch
    {
        400 => "Neispravan zahtev",
        401 => "Neautorizovan pristup",
        403 => "Zabranjen pristup",
        404 => "Resurs nije pronadjen",
        409 => "Konflikt",
        429 => "Previse zahteva",
        _ => "Greska servera",
    };
}
