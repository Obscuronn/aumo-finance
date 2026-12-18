namespace AumoBackend.AuInfrastructure.Services.Auth;

using System.Security.Claims;
using System.Threading.Tasks;
using AumoBackend.AuApplication.ViewModels;
using FluentValidation.Results;
using Microsoft.AspNetCore.Authentication;

public interface IAuthService
{
    Task<ValidationResult> ValidateLoginAsync(LoginRequest request);

    Task<ValidationResult> ValidateGoogleLoginAsync(GoogleLoginRequest request);

    Task<AuthResponseDto?> ProcessLoginAsync(LoginRequest request, string ipAddress, string headerUserAgent);

    Task<AuthResponseDto?> ProcessGoogleLoginAsync(GoogleLoginRequest request);

    AuthenticationProperties ConfigureGoogleRedirectProperties(string redirectUrl);

    Task<string?> ProcessGoogleCallbackAsync(ClaimsPrincipal principal, string loginProvider, string providerKey);

    /// <summary>Memuat info login eksternal dari sesi, lalu memprosesnya. Mengembalikan pesan galat atau null bila berhasil.</summary>
    Task<string?> HandleGoogleCallbackAsync();

    Task<UserProfileViewModel?> GetUserProfileAsync(ClaimsPrincipal userPrincipal);

    Task LogoutAsync();
}
