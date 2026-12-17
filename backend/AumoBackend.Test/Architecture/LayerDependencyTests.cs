using System.Linq;
using AumoBackend.AuApi;
using NetArchTest.Rules;
using Xunit;

namespace AumoBackend.Tests.Architecture;

public class LayerDependencyTests
{
    private const string DomainNs = "AumoBackend.AuDomain";
    private const string ApplicationNs = "AumoBackend.AuApplication";
    private const string InfrastructureNs = "AumoBackend.AuInfrastructure";
    private const string ApiNs = "AumoBackend.AuApi";

    private static System.Reflection.Assembly TargetAssembly =>
        System.Reflection.Assembly.Load("AumoBackend.AuApi");

    [Fact]
    public void Domain_Should_Not_Depend_On_Outer_Layers()
    {
        var result = Types.InAssembly(TargetAssembly)
            .That().ResideInNamespaceStartingWith(DomainNs)
            .ShouldNot()
            .HaveDependencyOnAny(ApplicationNs, InfrastructureNs, ApiNs)
            .GetResult();

        Assert.True(result.IsSuccessful, FormatFailure(result));
    }

    [Fact]
    public void Application_Should_Not_Depend_On_Infrastructure_Or_Api()
    {
        var result = Types.InAssembly(TargetAssembly)
            .That().ResideInNamespaceStartingWith(ApplicationNs)
            .ShouldNot()
            .HaveDependencyOnAny(InfrastructureNs, ApiNs)
            .GetResult();

        Assert.True(result.IsSuccessful, FormatFailure(result));
    }

    [Fact]
    public void Infrastructure_Should_Not_Depend_On_Api()
    {
        var result = Types.InAssembly(TargetAssembly)
            .That().ResideInNamespaceStartingWith(InfrastructureNs)
            .ShouldNot()
            .HaveDependencyOn(ApiNs)
            .GetResult();

        Assert.True(result.IsSuccessful, FormatFailure(result));
    }

    private static string FormatFailure(TestResult result)
    {
        if (result.FailingTypes is { Count: > 0 })
        {
            return "Pelanggaran dependensi: " +
                   string.Join(", ", result.FailingTypes.Select(t => t.FullName));
        }

        return "Aturan arsitektur tidak terpenuhi.";
    }
}