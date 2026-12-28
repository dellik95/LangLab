using LangLab.BuildingBlocks.Application.FeatureAccess;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Presentation.Http;
using Xunit;

namespace LangLab.ArchitectureTests;

public sealed class FeatureAccessGuardTests
{
    [Fact]
    public void BuiltInFeatureAccessRules_HaveDistinctAscendingExecutionOrder()
    {
        Assert.True(FeatureAccessRuleOrder.SubscriptionEntitlement < FeatureAccessRuleOrder.QuotaBudget);
    }

    [Fact]
    public void FeatureAccessMetadataAttributes_AllowMultipleDeclarationsOnEndpointsAndClasses()
    {
        var featureUsage = (AttributeUsageAttribute?)Attribute.GetCustomAttribute(
            typeof(RequiresFeatureAttribute),
            typeof(AttributeUsageAttribute));
        var quotaUsage = (AttributeUsageAttribute?)Attribute.GetCustomAttribute(
            typeof(RequiresQuotaAttribute),
            typeof(AttributeUsageAttribute));

        Assert.NotNull(featureUsage);
        Assert.NotNull(quotaUsage);
        Assert.True(featureUsage!.AllowMultiple);
        Assert.True(quotaUsage!.AllowMultiple);
        Assert.True(featureUsage.ValidOn.HasFlag(AttributeTargets.Method | AttributeTargets.Class));
        Assert.True(quotaUsage.ValidOn.HasFlag(AttributeTargets.Method | AttributeTargets.Class));
    }

    [Fact]
    public void BuiltInQuotaCheckers_ImplementModularSpiAcrossAiAndTranslationModules()
    {
        var aiCheckers = typeof(LangLab.Ai.Application.AiModuleEndpoints).Assembly
            .GetTypes()
            .Where(t => !t.IsAbstract && typeof(IQuotaResourceChecker).IsAssignableFrom(t))
            .ToArray();

        var translationCheckers = typeof(LangLab.Translation.Application.TranslationModuleEndpoints).Assembly
            .GetTypes()
            .Where(t => !t.IsAbstract && typeof(IQuotaResourceChecker).IsAssignableFrom(t))
            .ToArray();

        Assert.NotEmpty(aiCheckers);
        Assert.NotEmpty(translationCheckers);
    }
}
