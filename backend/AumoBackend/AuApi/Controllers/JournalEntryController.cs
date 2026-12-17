namespace AumoBackend.AuApi.Controllers;

using System;
using System.Security.Claims;
using System.Threading.Tasks;
using AumoBackend.AuApi.Extensions;
using AumoBackend.AuApplication.Services.JournalEntry;
using AumoBackend.AuApplication.ViewModels;
using AumoBackend.Validators.Common;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route("/journal-entry")]
[Authorize(AuthenticationSchemes = "Identity.Application,Bearer")]
public class JournalEntryController : ControllerBase
{
    private readonly IJournalEntryService journalEntryService;
    private readonly IValidator<CreateJournalEntryRequest> createValidator;
    private readonly IValidator<CreateCorrectingEntryRequest> correctingValidator;
    private readonly IValidator<SearchDescriptionsQuery> searchValidator;
    private readonly IValidator<NextTransactionNumberQuery> nextNumberValidator;

    public JournalEntryController(
        IJournalEntryService journalEntryService,
        IValidator<CreateJournalEntryRequest> createValidator,
        IValidator<CreateCorrectingEntryRequest> correctingValidator,
        IValidator<SearchDescriptionsQuery> searchValidator,
        IValidator<NextTransactionNumberQuery> nextNumberValidator)
    {
        this.journalEntryService = journalEntryService;
        this.createValidator = createValidator;
        this.correctingValidator = correctingValidator;
        this.searchValidator = searchValidator;
        this.nextNumberValidator = nextNumberValidator;
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id)
    {
        var userId = this.GetCurrentUserId();
        if (userId == Guid.Empty) return this.UnauthorizedUser();

        var entry = await this.journalEntryService.GetByIdAsync(userId, id);
        if (entry == null) return this.NotFound(new { success = false, message = "Journal entry not found." });

        return this.Ok(new { success = true, entry });
    }

    [HttpPost("create")]
    public async Task<IActionResult> Create([FromBody] CreateJournalEntryRequest request)
    {
        var userId = this.GetCurrentUserId();
        if (userId == Guid.Empty) return this.UnauthorizedUser();

        var validation = await this.createValidator.ValidateAsync(request);
        if (!validation.IsValid) return this.BadRequest(validation.ToErrorResponse());

        try
        {
            var result = await this.journalEntryService.CreateAsync(userId, request.ToServiceRequest());
            return this.Ok(new
            {
                success = true,
                message = $"Journal entry {result.TransactionNumber} has been posted.",
                entryId = result.Id,
                transactionNumber = result.TransactionNumber,
            });
        }
        catch (Exception ex)
        {
            return this.HandleServiceException(ex);
        }
    }

    /// <summary>
    /// Correcting Entry: mencatat jurnal koreksi baru atas jurnal yang sudah diposting. Jurnal sumber tidak
    /// diubah dan tidak dihapus. Sengaja tidak ada rute PUT/PATCH/DELETE untuk jurnal.
    /// </summary>
    [HttpPost("{id:int}/correcting-entry")]
    public async Task<IActionResult> CreateCorrectingEntry(int id, [FromBody] CreateCorrectingEntryRequest request)
    {
        var userId = this.GetCurrentUserId();
        if (userId == Guid.Empty) return this.UnauthorizedUser();

        var validation = await this.correctingValidator.ValidateAsync(request);
        if (!validation.IsValid) return this.BadRequest(validation.ToErrorResponse());

        try
        {
            var result = await this.journalEntryService.CreateCorrectingAsync(userId, id, request);
            return this.Ok(new
            {
                success = true,
                message = $"Correcting entry {result.TransactionNumber} has been posted for journal entry {id}.",
                entryId = result.Id,
                transactionNumber = result.TransactionNumber,
                sourceEntryId = id,
                journalType = result.JournalType,
            });
        }
        catch (Exception ex)
        {
            return this.HandleServiceException(ex);
        }
    }

    [HttpGet("search-descriptions")]
    public async Task<IActionResult> SearchDescriptions([FromQuery] SearchDescriptionsQuery request)
    {
        var validation = await this.searchValidator.ValidateAsync(request);
        if (!validation.IsValid) return this.BadRequest(validation.ToErrorResponse());

        var q = request.Q ?? string.Empty;
        if (string.IsNullOrWhiteSpace(q) || q.Trim().Length < 2) return this.Ok(Array.Empty<string>());

        var userId = this.GetCurrentUserId();
        if (userId == Guid.Empty) return this.UnauthorizedUser();

        var results = await this.journalEntryService.SearchLineDescriptionsAsync(userId, q.Trim());
        return this.Ok(results);
    }

    [HttpGet("next-transaction-number")]
    public async Task<IActionResult> GetNextTransactionNumber([FromQuery] NextTransactionNumberQuery request)
    {
        var validation = await this.nextNumberValidator.ValidateAsync(request);
        if (!validation.IsValid) return this.BadRequest(validation.ToErrorResponse());

        var userId = this.GetCurrentUserId();
        if (userId == Guid.Empty) return this.UnauthorizedUser();

        var journalType = request.JournalType ?? "General";
        string nextNumber = await this.journalEntryService.GetNextTransactionNumberAsync(userId, journalType, request.EntryDate);

        return this.Ok(new { success = true, transactionNumber = nextNumber });
    }

    private Guid GetCurrentUserId()
    {
        var userIdStr = this.User.FindFirstValue(ClaimTypes.NameIdentifier)
                     ?? this.User.FindFirstValue("sub");

        return Guid.TryParse(userIdStr, out Guid userId) ? userId : Guid.Empty;
    }

    private UnauthorizedObjectResult UnauthorizedUser() =>
        this.Unauthorized(new { success = false, message = "User identity is invalid or expired." });
}
