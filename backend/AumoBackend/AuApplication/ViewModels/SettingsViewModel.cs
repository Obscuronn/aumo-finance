namespace AumoBackend.AuApplication.ViewModels
{
    using System;
    using System.Collections.Generic;
    using System.ComponentModel.DataAnnotations;

    public class GuardianDashboardViewModel
    {
        public SecurityStatusViewModel SecurityStatus { get; set; } = new();

        public List<LoginActivityViewModel> RecentActivities { get; set; } = new();

        public List<ActiveSessionViewModel> ActiveSessions { get; set; } = new();
    }

    public class SecurityStatusViewModel
    {
        public string StatusLevel { get; set; } = "Good";

        public int ActiveSessionsCount { get; set; }

        public int FailedAttemptsLast24Hours { get; set; }

        public DateTime? LastSuccessfulLogin { get; set; }
    }

    public class LoginActivityViewModel
    {
        public Guid Id { get; set; }

        public string? ActivityType { get; set; }

        public string? Device { get; set; }

        public string? OperatingSystem { get; set; }

        public string? Browser { get; set; }

        public string? IpAddress { get; set; }

        public string? Country { get; set; }

        public bool IsSuccess { get; set; }

        public DateTime CreatedAt { get; set; }
    }

    public class ActiveSessionViewModel
    {
        public Guid Id { get; set; }

        public string? DeviceName { get; set; }

        public string? OperatingSystem { get; set; }

        public string? Browser { get; set; }

        public string? IpAddress { get; set; }

        public string? Country { get; set; }

        public bool IsCurrent { get; set; }

        public DateTime LastActivityAt { get; set; }
    }

    public class SettingsViewModel
    {
        [Display(Name = "Mode Gelap")]
        public bool IsDarkMode { get; set; }

        [Display(Name = "Peringatan Sistem")]
        public bool EnableSystemAlerts { get; set; } = true;
    }

    public class UpdateProfileRequest
    {
        public string? FullName { get; set; }

        public string? UserName { get; set; }

        public string? PhoneNumber { get; set; }

        public string? Bio { get; set; }

        public string? AvatarUrl { get; set; }
    }

    public class ChangePasswordRequest
    {
        public string CurrentPassword { get; set; } = string.Empty;

        public string NewPassword { get; set; } = string.Empty;
    }

    public class ServiceResult
    {
        public bool Success { get; set; }

        public string Message { get; set; } = string.Empty;

        public object? Data { get; set; }

        public int StatusCode { get; set; } = 200;

        public static ServiceResult Ok(string message = "", object? data = null) =>
            new() { Success = true, Message = message, Data = data, StatusCode = 200 };

        public static ServiceResult BadRequest(string message) =>
            new() { Success = false, Message = message, StatusCode = 400 };

        public static ServiceResult Unauthorized(string message = "Unauthorized access.") =>
            new() { Success = false, Message = message, StatusCode = 401 };

        public static ServiceResult InternalServerError(string message) =>
            new() { Success = false, Message = message, StatusCode = 500 };
    }
}
