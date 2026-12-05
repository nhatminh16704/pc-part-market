#nullable enable

namespace eShop.Identity.API.Features.Auth;

public record UserDto(
    string Id,
    string Email,
    string? UserName,
    string? PhoneNumber,
    string Status,
    string UserType,
    string? Role,
    IReadOnlyList<string>? Roles = null,
    IReadOnlyList<string>? Permissions = null
);

public record AuthResponse(
    string AccessToken,
    long ExpiresIn
);

public record RefreshTokenRequest(
    string? RefreshToken
);

public record LogoutRequest(
    string? RefreshToken
);

public record GoogleLoginRequest(
    string IdToken
);
