namespace AumoBackend.AuInfrastructure.Models;

using System;

public partial class Notification
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public string Title { get; set; } = null!;

    public string Message { get; set; } = null!;

    public string Type { get; set; } = null!;

    public bool IsRead { get; set; }

    public string? TargetUrl { get; set; }

    public DateTime CreatedAt { get; set; }

    public virtual ApplicationUser User { get; set; } = null!;
}
