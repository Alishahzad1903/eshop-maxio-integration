using System.Net;

namespace eShop.Subscriptions.API.Maxio;

public sealed class MaxioApiException(string message, HttpStatusCode statusCode, string responseBody)
    : Exception(message)
{
    public HttpStatusCode StatusCode { get; } = statusCode;
    public string ResponseBody { get; } = responseBody;
}
