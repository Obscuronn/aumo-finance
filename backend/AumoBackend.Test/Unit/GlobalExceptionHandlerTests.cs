namespace AumoBackend.Test.Unit;

using System.Text.Json;
using AumoBackend.AuApi.Middlewares;
using AumoBackend.AuDomain.Domain;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;

public class GlobalExceptionHandlerTests
{
    [Fact]
    public void DomainRuleViolation_Maps400() => AssertStatus(new DomainRuleViolation("x"), 400);

    [Fact]
    public void KeyNotFound_Maps404() => AssertStatus(new KeyNotFoundException("x"), 404);

    [Fact]
    public void ConcurrencyException_Maps409() => AssertStatus(new DbUpdateConcurrencyException("x"), 409);

    [Fact]
    public void PlainInvalidOperation_IsNotMapped()
    {
        Assert.False(ApiExceptionMap.TryGetStatusCode(new InvalidOperationException("x"), out var status));
        Assert.Equal(0, status);
    }

    [Fact]
    public async Task DomainRuleViolation_WritesStatusAndSameBodyShape()
    {
        var (handled, context) = await Run(new DomainRuleViolation("Total debit must equal total credit before posting."), "Production");

        Assert.True(handled);
        Assert.Equal(400, context.Response.StatusCode);
        var json = await ReadBody(context);
        Assert.False(json.GetProperty("success").GetBoolean());
        Assert.Equal("Total debit must equal total credit before posting.", json.GetProperty("message").GetString());
    }

    [Fact]
    public async Task ConcurrencyException_HidesInternalMessage()
    {
        var (_, context) = await Run(new DbUpdateConcurrencyException("detail internal"), "Production");

        Assert.Equal(409, context.Response.StatusCode);
        var json = await ReadBody(context);
        Assert.Equal(ApiExceptionMap.ConcurrencyMessage, json.GetProperty("message").GetString());
    }

    [Fact]
    public async Task UnknownException_Production_Is500WithoutDetail()
    {
        var (handled, context) = await Run(new NullReferenceException("rahasia"), "Production");

        Assert.True(handled);
        Assert.Equal(500, context.Response.StatusCode);
        var json = await ReadBody(context);
        Assert.DoesNotContain("rahasia", json.ToString());
        Assert.False(json.TryGetProperty("detail", out _));
    }

    [Fact]
    public async Task UnknownException_Development_IncludesDetail()
    {
        var (_, context) = await Run(new NullReferenceException("rahasia"), Environments.Development);

        Assert.Equal(500, context.Response.StatusCode);
        var json = await ReadBody(context);
        Assert.Contains("rahasia", json.GetProperty("detail").GetString());
    }

    private static void AssertStatus(Exception exception, int expected)
    {
        Assert.True(ApiExceptionMap.TryGetStatusCode(exception, out var status));
        Assert.Equal(expected, status);
    }

    private static async Task<(bool Handled, DefaultHttpContext Context)> Run(Exception exception, string environmentName)
    {
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();
        var handler = new GlobalExceptionHandler(NullLogger<GlobalExceptionHandler>.Instance, new FakeEnvironment(environmentName));
        var handled = await handler.TryHandleAsync(context, exception, CancellationToken.None);
        return (handled, context);
    }

    private static async Task<JsonElement> ReadBody(DefaultHttpContext context)
    {
        context.Response.Body.Position = 0;
        using var document = await JsonDocument.ParseAsync(context.Response.Body);
        return document.RootElement.Clone();
    }

    private sealed class FakeEnvironment : IHostEnvironment
    {
        public FakeEnvironment(string environmentName) => EnvironmentName = environmentName;

        public string EnvironmentName { get; set; }

        public string ApplicationName { get; set; } = "AumoBackend.Test";

        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;

        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
