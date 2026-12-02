namespace EventHub.API.Auth;

public sealed class RegisterRequest
{
    public string FullName { get; init; } = string.Empty;

    public string Email { get; init; } = string.Empty;

    public string Password { get; init; } = string.Empty;
}

public sealed class LoginRequest
{
    public string Email { get; init; } = string.Empty;

    public string Password { get; init; } = string.Empty;
}

public sealed record AuthResponse(
    string AccessToken,
    DateTimeOffset ExpiresAt,
    string UserId,
    string Email,
    IReadOnlyList<string> Roles);

public sealed record AssignEventOrganiserRequest(string? Email);

public sealed record RoleAssignmentResponse(
    string Role,
    bool Assigned,
    string Message);
