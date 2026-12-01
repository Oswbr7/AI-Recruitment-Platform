using AuthService.Application.Features.Auth.Login;
using MediatR;

namespace AuthService.Application.Features.Auth.Commands;

public record LoginCommand(
    string Email,
    string Password
) : IRequest<LoginResponse>;
