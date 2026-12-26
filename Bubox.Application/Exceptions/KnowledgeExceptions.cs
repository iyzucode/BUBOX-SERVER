namespace Bubox.Application.Exceptions;

/// <summary>Input admin untuk materi Pengetahuan tidak valid.</summary>
public class InvalidKnowledgeException(string message)
    : Exception(message);

public class KnowledgeNotFoundException(string message = "Materi tidak ditemukan.")
    : Exception(message);
