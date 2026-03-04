namespace AiOverviewTracker.Application.Abstractions;

public sealed class RequestValidationException : Exception
{
    public RequestValidationException(string message) : base(message)
    {
    }
}
