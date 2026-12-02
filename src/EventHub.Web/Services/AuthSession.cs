namespace EventHub.Web.Services;

public sealed class AuthSession
{
    private string[] _roles = [];

    public event Action? Changed;

    public string? AccessToken { get; private set; }

    public string? UserId { get; private set; }

    public string? Email { get; private set; }

    public DateTimeOffset ExpiresAt { get; private set; }

    public IReadOnlyList<string> Roles => _roles;

    public bool IsAuthenticated =>
        !string.IsNullOrWhiteSpace(AccessToken) &&
        ExpiresAt > DateTimeOffset.UtcNow;

    public bool HasRole(string role)
    {
        return IsAuthenticated &&
               _roles.Contains(role, StringComparer.OrdinalIgnoreCase);
    }

    public void SignIn(AuthApiResponse response)
    {
        AccessToken = response.AccessToken;
        UserId = response.UserId;
        Email = response.Email;
        ExpiresAt = response.ExpiresAt;
        _roles = response.Roles.ToArray();
        Changed?.Invoke();
    }

    public void Clear()
    {
        AccessToken = null;
        UserId = null;
        Email = null;
        ExpiresAt = DateTimeOffset.MinValue;
        _roles = [];
        Changed?.Invoke();
    }
}

public sealed record AuthApiResponse(
    string AccessToken,
    DateTimeOffset ExpiresAt,
    string UserId,
    string Email,
    IReadOnlyList<string> Roles);

public sealed record RegisterApiRequest(
    string FullName,
    string Email,
    string Password);

public sealed record AssignEventOrganiserApiRequest(string Email);

public sealed record RoleAssignmentApiResponse(
    string Role,
    bool Assigned,
    string Message);

public sealed record LoginApiRequest(
    string Email,
    string Password);
