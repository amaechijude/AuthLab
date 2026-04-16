using System.Net;

namespace AuthLab.Common.Exceptions;

public abstract class AppExceptions(string message, HttpStatusCode statusCode) : Exception(message)
{
    public HttpStatusCode StatusCode { get; } = statusCode;
}
