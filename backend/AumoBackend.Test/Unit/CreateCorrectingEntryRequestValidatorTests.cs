namespace AumoBackend.Test.Unit;

using AumoBackend.AuApplication.ViewModels;
using AumoBackend.Validators.JournalEntry;

public class CreateCorrectingEntryRequestValidatorTests
{
    private static readonly CreateCorrectingEntryRequestValidator Validator = new();

    private static CreateCorrectingEntryRequest Valid() => new()
    {
        EntryDate = new DateTime(2026, 1, 10),
        Reason = "Salah nominal",
        Lines = new()
        {
            new() { AccountId = 1, Debit = 100m },
            new() { AccountId = 2, Credit = 100m },
        },
    };

    [Fact]
    public void ValidRequest_Passes() => Assert.True(Validator.Validate(Valid()).IsValid);

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void BlankReason_Fails(string reason)
    {
        var request = Valid();
        request.Reason = reason;

        var result = Validator.Validate(request);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.ErrorMessage == "Reason for correction is required.");
    }

    [Fact]
    public void ReasonOver100Characters_Fails()
    {
        var request = Valid();
        request.Reason = new string('x', 101);

        Assert.False(Validator.Validate(request).IsValid);
    }

    [Fact]
    public void UnbalancedLines_Fail()
    {
        var request = Valid();
        request.Lines[1].Credit = 90m;

        var result = Validator.Validate(request);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.ErrorMessage.Contains("Total debit must equal total credit"));
    }

    [Fact]
    public void SingleEffectiveLine_Fails()
    {
        var request = Valid();
        request.Lines = new() { new() { AccountId = 1, Debit = 100m } };

        Assert.False(Validator.Validate(request).IsValid);
    }

    [Fact]
    public void LineDescriptionOver100Characters_Fails()
    {
        var request = Valid();
        request.Lines[0].LineDescription = new string('x', 101);

        Assert.False(Validator.Validate(request).IsValid);
    }

    [Fact]
    public void NullLines_Fail()
    {
        var request = Valid();
        request.Lines = null!;

        Assert.False(Validator.Validate(request).IsValid);
    }

    [Fact]
    public void EntryDateOutOfRange_Fails()
    {
        var request = Valid();
        request.EntryDate = new DateTime(1999, 12, 31);

        Assert.False(Validator.Validate(request).IsValid);
    }
}
