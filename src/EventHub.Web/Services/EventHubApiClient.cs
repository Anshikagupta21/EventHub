using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using EventHub.Application.Bookings;
using EventHub.Application.Events;

namespace EventHub.Web.Services;

public sealed class EventHubApiClient(HttpClient httpClient, AuthSession session)
{
    public Task<AuthApiResponse> LoginAsync(
        LoginApiRequest request,
        CancellationToken cancellationToken = default)
    {
        return PostJsonAsync<LoginApiRequest, AuthApiResponse>(
            "/api/auth/login",
            request,
            cancellationToken);
    }

    public Task RegisterAsync(
        RegisterApiRequest request,
        CancellationToken cancellationToken = default)
    {
        return PostWithoutResponseAsync(
            "/api/auth/register",
            request,
            cancellationToken);
    }

    public Task<RoleAssignmentApiResponse> AssignEventOrganiserAsync(
        string email,
        CancellationToken cancellationToken = default)
    {
        return PostJsonAsync<AssignEventOrganiserApiRequest, RoleAssignmentApiResponse>(
            "/api/admin/users/event-organiser",
            new AssignEventOrganiserApiRequest(email),
            cancellationToken);
    }

    public Task<IReadOnlyList<EventDto>> GetPublishedEventsAsync(
        CancellationToken cancellationToken = default)
    {
        return GetJsonAsync<IReadOnlyList<EventDto>>(
            "/api/events",
            cancellationToken);
    }

    public Task<EventDto> GetEventAsync(
        int eventId,
        CancellationToken cancellationToken = default)
    {
        return GetJsonAsync<EventDto>(
            $"/api/events/{eventId}",
            cancellationToken);
    }

    public Task<IReadOnlyList<EventDto>> GetManagedEventsAsync(
        CancellationToken cancellationToken = default)
    {
        return GetJsonAsync<IReadOnlyList<EventDto>>(
            "/api/events/manage",
            cancellationToken);
    }

    public Task<EventDto> CreateEventAsync(
        EventWriteRequest request,
        CancellationToken cancellationToken = default)
    {
        return PostJsonAsync<EventWriteRequest, EventDto>(
            "/api/events",
            request,
            cancellationToken);
    }

    public Task<EventDto> UpdateEventAsync(
        int eventId,
        EventWriteRequest request,
        CancellationToken cancellationToken = default)
    {
        return PutJsonAsync<EventWriteRequest, EventDto>(
            $"/api/events/{eventId}",
            request,
            cancellationToken);
    }

    public Task<EventDto> PublishEventAsync(
        int eventId,
        CancellationToken cancellationToken = default)
    {
        return PostWithoutResponseAsync<EventDto>(
            $"/api/events/{eventId}/publish",
            cancellationToken);
    }

    public Task<EventDto> CancelEventAsync(
        int eventId,
        CancellationToken cancellationToken = default)
    {
        return PostWithoutResponseAsync<EventDto>(
            $"/api/events/{eventId}/cancel",
            cancellationToken);
    }

    public Task<BookingDto> CreateBookingAsync(
        int eventId,
        CancellationToken cancellationToken = default)
    {
        return PostWithoutResponseAsync<BookingDto>(
            $"/api/events/{eventId}/bookings",
            cancellationToken);
    }

    public Task<IReadOnlyList<BookingDto>> GetMyBookingsAsync(
        CancellationToken cancellationToken = default)
    {
        return GetJsonAsync<IReadOnlyList<BookingDto>>(
            "/api/bookings/mine",
            cancellationToken);
    }

    public Task<BookingDto> CancelBookingAsync(
        int bookingId,
        CancellationToken cancellationToken = default)
    {
        return PostWithoutResponseAsync<BookingDto>(
            $"/api/bookings/{bookingId}/cancel",
            cancellationToken);
    }

    public Task<IReadOnlyList<BookingDto>> GetEventBookingsAsync(
        int eventId,
        CancellationToken cancellationToken = default)
    {
        return GetJsonAsync<IReadOnlyList<BookingDto>>(
            $"/api/events/{eventId}/bookings",
            cancellationToken);
    }

    private async Task<TResponse> GetJsonAsync<TResponse>(
        string path,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        using var response = await SendAsync(request, cancellationToken);
        return await ReadResponseAsync<TResponse>(response, cancellationToken);
    }

    private async Task<TResponse> PostJsonAsync<TRequest, TResponse>(
        string path,
        TRequest value,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = JsonContent.Create(value)
        };
        using var response = await SendAsync(request, cancellationToken);
        return await ReadResponseAsync<TResponse>(response, cancellationToken);
    }

    private async Task<TResponse> PutJsonAsync<TRequest, TResponse>(
        string path,
        TRequest value,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, path)
        {
            Content = JsonContent.Create(value)
        };
        using var response = await SendAsync(request, cancellationToken);
        return await ReadResponseAsync<TResponse>(response, cancellationToken);
    }

    private async Task PostWithoutResponseAsync<TRequest>(
        string path,
        TRequest value,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = JsonContent.Create(value)
        };
        using var response = await SendAsync(request, cancellationToken);
    }

    private async Task<TResponse> PostWithoutResponseAsync<TResponse>(
        string path,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, path);
        using var response = await SendAsync(request, cancellationToken);
        return await ReadResponseAsync<TResponse>(response, cancellationToken);
    }

    private async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(session.AccessToken))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue(
                "Bearer",
                session.AccessToken);
        }

        HttpResponseMessage response;
        try
        {
            response = await httpClient.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new ApiException(
                HttpStatusCode.RequestTimeout,
                "The EventHub API request timed out. Please try again.");
        }

        if (response.IsSuccessStatusCode)
        {
            return response;
        }

        var exception = await CreateApiExceptionAsync(response, cancellationToken);
        var isUnauthorized = response.StatusCode == HttpStatusCode.Unauthorized;
        response.Dispose();
        if (isUnauthorized)
        {
            session.Clear();
        }

        throw exception;
    }

    private static async Task<TResponse> ReadResponseAsync<TResponse>(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        TResponse? value;
        try
        {
            value = await response.Content.ReadFromJsonAsync<TResponse>(
                cancellationToken: cancellationToken);
        }
        catch (JsonException)
        {
            throw new ApiException(
                response.StatusCode,
                "The API response could not be read. Please try again.");
        }

        return value ?? throw new InvalidOperationException(
            "The API returned a successful response without the expected response body.");
    }

    private static async Task<ApiException> CreateApiExceptionAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        var validationErrors = new Dictionary<string, string[]>();
        string? message = null;

        if (!string.IsNullOrWhiteSpace(body))
        {
            try
            {
                using var document = JsonDocument.Parse(body);
                var root = document.RootElement;
                if (root.ValueKind == JsonValueKind.Object)
                {
                    message = ReadString(root, "message")
                        ?? ReadString(root, "detail")
                        ?? ReadString(root, "title");

                    if (root.TryGetProperty("errors", out var errors) &&
                        errors.ValueKind == JsonValueKind.Object)
                    {
                        foreach (var error in errors.EnumerateObject())
                        {
                            if (error.Value.ValueKind == JsonValueKind.Array)
                            {
                                validationErrors[error.Name] = error.Value
                                    .EnumerateArray()
                                    .Where(item => item.ValueKind == JsonValueKind.String)
                                    .Select(item => item.GetString() ?? string.Empty)
                                    .ToArray();
                            }
                        }
                    }
                }
            }
            catch (JsonException)
            {
                message = null;
            }
        }

        message ??= response.ReasonPhrase ??
                    $"The API request failed with status {(int)response.StatusCode}.";
        return new ApiException(
            response.StatusCode,
            message,
            validationErrors);
    }

    private static string? ReadString(JsonElement element, string propertyName)
    {
        return element.TryGetProperty(propertyName, out var value) &&
               value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
    }
}
