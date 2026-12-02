using System.Net;

namespace EventHub.Web.Services;

public sealed class ApiException(
    HttpStatusCode statusCode,
    string message,
    IReadOnlyDictionary<string, string[]>? validationErrors = null)
    : Exception(message)
{
    public HttpStatusCode StatusCode { get; } = statusCode;

    public IReadOnlyDictionary<string, string[]> ValidationErrors { get; } =
        validationErrors ?? new Dictionary<string, string[]>();
}
