namespace Mnemo.Application.Documents;

public sealed class DocumentValidationException(string message) : Exception(message);

public sealed class DocumentTooLargeException(string message) : Exception(message);

public sealed class DocumentNotFoundException(Guid id) : Exception($"Документ {id} не найден.");

public sealed class DocumentConflictException(string message) : Exception(message);
