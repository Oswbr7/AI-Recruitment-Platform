using BuildingBlocks.Application.Common.Errors;

namespace AuthService.Application.Common.Errors;

public static class UserErrors
{
    public static readonly Error EmailAlreadyExists =
        new(
            "User.EmailAlreadyExists",
            "Email already exists.",
            ErrorType.Conflict);

    public static readonly Error InvalidCredentials =
        new(
            "User.InvalidCredentials",
            "Invalid email or password.",
            ErrorType.Unauthorized);

    public static readonly Error InvalidCurrentPassword =
        new(
            "User.InvalidCurrentPassword",
            "The current password is incorrect.",
            ErrorType.Validation);

    public static readonly Error UserNotFound =
        new(
            "User.NotFound",
            "User was not found.",
            ErrorType.NotFound);

    public static readonly Error InvalidRefreshToken =
        new(
            "User.InvalidRefreshToken",
            "The refresh token is invalid, expired or revoked.",
            ErrorType.Unauthorized);

    public static readonly Error InvalidResetToken =
        new(
            "User.InvalidResetToken",
            "The password reset token is invalid, expired or already used.",
            ErrorType.Validation);
}
