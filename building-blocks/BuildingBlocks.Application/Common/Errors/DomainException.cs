namespace BuildingBlocks.Application.Common.Errors;

/// <summary>
/// Excepción de dominio con un <see cref="Error"/> tipado (código,
/// descripción y tipo). Es el estilo de error de TODA la plataforma
/// (unificación 2026-11-30): los handlers lanzan DomainException con un
/// Error de dominio (p.ej. UserErrors.InvalidCredentials) y el
/// GlobalExceptionHandler lo mapea al status HTTP según ErrorType
/// (Validation→400, Unauthorized→401, Forbidden→403, NotFound→404,
/// Conflict→409, Failure→500). Reemplaza a la antigua monada
/// Common.Errors.Result, retirada en la unificación.
/// </summary>
public sealed class DomainException : Exception
{
    public Error Error { get; }

    public DomainException(Error error)
        : base(error.Description)
    {
        Error = error;
    }
}
