namespace AumoBackend.Test.Unit;

using AumoBackend.AuDomain.Domain;

public class GeneralLedgerBuilderTests
{
    private const int Cash = 1;
    private const int Equity = 2;
    private const int Revenue = 3;

    private static readonly IReadOnlyDictionary<int, string?> Types = new Dictionary<int, string?>
    {
        [Cash] = "Assets",
        [Equity] = "Equity",
        [Revenue] = "OperatingIncome",
    };

    private static DateTime D(int day) => new(2026, 1, day, 0, 0, 0, DateTimeKind.Utc);

    private static LedgerSourceLine L(
        int lineId, int accountId, int entryId, int order, int day, decimal debit, decimal credit, string? description = null) =>
        new(lineId, accountId, entryId, order, D(day), $"TX-{entryId}", description, debit, credit);

    [Fact]
    public void BuildLedger_DebitNormalAccount_AccumulatesDebitMinusCredit()
    {
        var rows = GeneralLedgerBuilder.BuildLedger(
            new[] { L(1, Cash, 1, 0, 5, 1000m, 0m), L(3, Cash, 2, 0, 10, 0m, 300m) },
            Types);

        Assert.Equal(new[] { 1000m, 700m }, rows.Select(r => r.RunningBalance).ToArray());
        Assert.All(rows, r => Assert.Equal(LedgerBucket.Permanent, r.Bucket));
    }

    [Fact]
    public void BuildLedger_CreditNormalAccount_AccumulatesCreditMinusDebit()
    {
        var rows = GeneralLedgerBuilder.BuildLedger(
            new[] { L(2, Equity, 1, 1, 5, 0m, 1000m), L(4, Equity, 2, 1, 10, 300m, 0m) },
            Types);

        Assert.Equal(new[] { 1000m, 700m }, rows.Select(r => r.RunningBalance).ToArray());
    }

    [Fact]
    public void BuildLedger_SplitsPermanentAndTemporaryByAccountType()
    {
        var rows = GeneralLedgerBuilder.BuildLedger(
            new[] { L(1, Cash, 1, 0, 5, 500m, 0m), L(2, Revenue, 1, 1, 5, 0m, 500m) },
            Types);

        Assert.Equal(LedgerBucket.Permanent, rows.Single(r => r.AccountId == Cash).Bucket);
        Assert.Equal(LedgerBucket.Temporary, rows.Single(r => r.AccountId == Revenue).Bucket);
        Assert.Equal(500m, rows.Single(r => r.AccountId == Revenue).RunningBalance);
    }

    [Fact]
    public void BuildLedger_OrdersLinesByDateThenEntryThenLineOrder_NotByInputOrder()
    {
        var rows = GeneralLedgerBuilder.BuildLedger(
            new[]
            {
                L(30, Cash, 3, 0, 20, 30m, 0m),
                L(11, Cash, 2, 1, 10, 20m, 0m),
                L(10, Cash, 2, 0, 10, 10m, 0m),
                L(5, Cash, 1, 0, 1, 1m, 0m),
            },
            Types);

        Assert.Equal(new[] { 5, 10, 11, 30 }, rows.Select(r => r.LineId).ToArray());
        Assert.Equal(new[] { 1m, 11m, 31m, 61m }, rows.Select(r => r.RunningBalance).ToArray());
    }

    [Fact]
    public void BuildLedger_OrdersAccountsByAccountId()
    {
        var rows = GeneralLedgerBuilder.BuildLedger(
            new[] { L(2, Equity, 1, 1, 5, 0m, 50m), L(1, Cash, 1, 0, 5, 50m, 0m) },
            Types);

        Assert.Equal(new[] { Cash, Equity }, rows.Select(r => r.AccountId).ToArray());
    }

    [Fact]
    public void BuildLedger_RunningBalanceRestartsPerAccount()
    {
        var rows = GeneralLedgerBuilder.BuildLedger(
            new[] { L(1, Cash, 1, 0, 5, 100m, 0m), L(2, Equity, 1, 1, 5, 0m, 100m), L(3, Cash, 2, 0, 6, 40m, 0m) },
            Types);

        Assert.Equal(new[] { 100m, 140m }, rows.Where(r => r.AccountId == Cash).Select(r => r.RunningBalance).ToArray());
        Assert.Equal(new[] { 100m }, rows.Where(r => r.AccountId == Equity).Select(r => r.RunningBalance).ToArray());
    }

    [Fact]
    public void BuildLedger_SkipsAccountsMissingFromTypesOrUnknownType()
    {
        var types = new Dictionary<int, string?> { [Cash] = "Assets", [Equity] = "Mystery", [9] = null };

        var rows = GeneralLedgerBuilder.BuildLedger(
            new[]
            {
                L(1, Cash, 1, 0, 5, 10m, 0m),
                L(2, Equity, 1, 1, 5, 0m, 10m),
                L(3, 9, 2, 0, 6, 1m, 0m),
                L(4, 77, 3, 0, 7, 1m, 0m),
            },
            types);

        Assert.Equal(new[] { Cash }, rows.Select(r => r.AccountId).ToArray());
    }

    [Theory]
    [InlineData("Asset", true)]
    [InlineData("assets", true)]
    [InlineData("Liability", false)]
    [InlineData("Revenue", false)]
    [InlineData("Expenses", true)]
    public void BuildLedger_AcceptsLegacyTypeNames(string type, bool debitNormal)
    {
        var types = new Dictionary<int, string?> { [Cash] = type };

        var rows = GeneralLedgerBuilder.BuildLedger(new[] { L(1, Cash, 1, 0, 5, 80m, 30m) }, types);

        Assert.Equal(debitNormal ? 50m : -50m, rows.Single().RunningBalance);
    }

    [Fact]
    public void BuildLedger_NoLines_ReturnsEmpty() =>
        Assert.Empty(GeneralLedgerBuilder.BuildLedger(Array.Empty<LedgerSourceLine>(), Types));

    [Theory]
    [InlineData(true, 100, 0, 100, 0)]
    [InlineData(true, 100, 0, 250, 150)]
    [InlineData(false, 0, 100, 100, 0)]
    [InlineData(false, 40, 0, -40, 0)]
    public void BeginningBalance_IsRunningBalanceMinusEffectOfFirstLine(
        bool debitNormal, decimal debit, decimal credit, decimal running, decimal expected) =>
        Assert.Equal(expected, GeneralLedgerBuilder.BeginningBalance(debitNormal, debit, credit, running));

    // Penanda kedaluwarsa.
    private static IReadOnlyList<LedgerRow> Expected() => GeneralLedgerBuilder.BuildLedger(
        new[] { L(1, Cash, 1, 0, 5, 100m, 0m, "Setor"), L(2, Equity, 1, 1, 5, 0m, 100m, "Modal") },
        Types);

    [Fact]
    public void IsStale_IdenticalRows_IsFalse() =>
        Assert.False(GeneralLedgerBuilder.IsStale(Expected(), Expected()));

    [Fact]
    public void IsStale_BothEmpty_IsFalse() =>
        Assert.False(GeneralLedgerBuilder.IsStale(Array.Empty<LedgerRow>(), Array.Empty<LedgerRow>()));

    [Fact]
    public void IsStale_RowOrderDoesNotMatter() =>
        Assert.False(GeneralLedgerBuilder.IsStale(Expected(), Expected().Reverse().ToList()));

    [Fact]
    public void IsStale_NumericallyEqualDecimalsWithDifferentScale_IsFalse()
    {
        var stored = Expected().Select(r => r with { Debit = r.Debit * 1.00m, RunningBalance = r.RunningBalance * 1.00m }).ToList();

        Assert.False(GeneralLedgerBuilder.IsStale(Expected(), stored));
    }

    [Fact]
    public void IsStale_AmountChangedWithSameRowCount_IsTrue()
    {
        var stored = Expected().Select(r => r.AccountId == Cash ? r with { Debit = 90m, RunningBalance = 90m } : r).ToList();

        Assert.True(GeneralLedgerBuilder.IsStale(Expected(), stored));
    }

    [Fact]
    public void IsStale_RunningBalanceDiffers_IsTrue()
    {
        var stored = Expected().Select(r => r with { RunningBalance = r.RunningBalance + 1m }).ToList();

        Assert.True(GeneralLedgerBuilder.IsStale(Expected(), stored));
    }

    [Fact]
    public void IsStale_DescriptionOrDateOrAccountChanged_IsTrue()
    {
        var expected = Expected();

        Assert.True(GeneralLedgerBuilder.IsStale(expected, expected.Select(r => r with { LineDescription = "Lain" }).ToList()));
        Assert.True(GeneralLedgerBuilder.IsStale(expected, expected.Select(r => r with { EntryDate = D(6) }).ToList()));
        Assert.True(GeneralLedgerBuilder.IsStale(expected, expected.Select(r => r with { AccountId = 99 }).ToList()));
    }

    [Fact]
    public void IsStale_BucketDiffers_IsTrue()
    {
        var stored = Expected().Select(r => r with { Bucket = LedgerBucket.Temporary }).ToList();

        Assert.True(GeneralLedgerBuilder.IsStale(Expected(), stored));
    }

    [Fact]
    public void IsStale_MissingOrExtraRow_IsTrue()
    {
        var expected = Expected();

        Assert.True(GeneralLedgerBuilder.IsStale(expected, expected.Take(1).ToList()));
        Assert.True(GeneralLedgerBuilder.IsStale(expected.Take(1).ToList(), expected));
        Assert.True(GeneralLedgerBuilder.IsStale(expected, Array.Empty<LedgerRow>()));
    }

    [Fact]
    public void IsStale_DuplicatedStoredRowInPlaceOfAnother_IsTrue()
    {
        var expected = Expected();
        var stored = new List<LedgerRow> { expected[0], expected[0] };

        Assert.True(GeneralLedgerBuilder.IsStale(expected, stored));
    }
}
