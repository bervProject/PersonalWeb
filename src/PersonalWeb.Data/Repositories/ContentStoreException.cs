namespace PersonalWeb.Data.Repositories;

/// <summary>
/// Raised when the content store fails. The message is safe to show to users;
/// the inner exception carries the details for server-side logging.
/// </summary>
public class ContentStoreException : Exception
{
    public const string SafeMessage = "Something went wrong. Try again.";

    public ContentStoreException() : base(SafeMessage)
    {
    }

    public ContentStoreException(string message) : base(message)
    {
    }

    public ContentStoreException(string message, Exception? innerException) : base(message, innerException)
    {
    }
}
