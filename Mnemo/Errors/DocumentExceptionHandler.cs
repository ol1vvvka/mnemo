using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Mnemo.Application.Documents;
using Npgsql;

namespace Mnemo.Api.Errors;

public sealed class DocumentExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        var (status, detail) = exception switch
        {
            DocumentValidationException => (400, exception.Message),
            DocumentTooLargeException => (413, exception.Message),
            DocumentNotFoundException => (404, exception.Message),
            DocumentConflictException => (409, exception.Message),
            DbUpdateConcurrencyException => (409, "Документ изменён другим запросом."),
            NpgsqlException => (503, "Хранилище документов временно недоступно."),
            DbUpdateException => (503, "Не удалось сохранить документ."),
            _ => (0, string.Empty)
        };

        if (status == 0)
            return false;

        await Results.Problem(statusCode: status, detail: detail).ExecuteAsync(context);
        return true;
    }
}
