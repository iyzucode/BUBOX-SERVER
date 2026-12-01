namespace Bubox.Application.Exceptions;

/// <summary>Input admin untuk konten beranda tidak valid.</summary>
public class InvalidHomeContentException(string message)
    : Exception(message);

public class HomeContentNotFoundException(string message = "Konten beranda tidak ditemukan.")
    : Exception(message);
