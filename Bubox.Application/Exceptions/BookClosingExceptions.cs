namespace Bubox.Application.Exceptions;

public class InvalidBookClosingException(string message)
    : Exception(message);

public class BookClosingNotFoundException(string message = "Tutup buku tidak ditemukan.")
    : Exception(message);

/// <summary>Data berubah sejak pratinjau dilihat; pengguna perlu memeriksa ulang.</summary>
public class BookClosingConflictException(string message)
    : Exception(message);
