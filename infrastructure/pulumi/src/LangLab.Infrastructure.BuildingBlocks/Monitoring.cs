using Pulumi;
using Monitor = Pulumi.AzureNative.Monitor;

namespace LangLab.Infrastructure.BuildingBlocks;

public sealed class MonitoringArgs
{
    public required string Environment { get; init; }
    public required string Location { get; init; }
    public required Input<string> ResourceGroupName { get; init; }
    public required Input<string> AppInsightsId { get; init; }
    public required Input<string> LogAnalyticsId { get; init; }
    public required string AlertEmail { get; init; }
    public required double SloErrorRateThresholdPercent { get; init; }
    public required int SloP95LatencyMs { get; init; }
    public required InputMap<string> Tags { get; init; }
}
public sealed class LangLabMonitoring : ComponentResource
{

    public Output<string> ActionGroupId { get; }
    public Output<string[]> AlertRuleIds { get; }
    public LangLabMonitoring(string name, MonitoringArgs args) : base("langlab:infra:Monitoring", name)
    {
        var childOpts = new CustomResourceOptions { Parent = this };
        var isProd = args.Environment == "prod";
        var criticalSeverity = isProd ? 1 : 2;
        var warningSeverity = isProd ? 2 : 3;
        var actionGroup = new Monitor.ActionGroup($"{name}-ag", new Monitor.ActionGroupArgs
        {
            ResourceGroupName = args.ResourceGroupName,
            ActionGroupName = $"ag-langlab-{args.Environment}",
            GroupShortName = $"ll{args.Environment[..Math.Min(8, args.Environment.Length)]}",
            Location = "Global",
            Enabled = true,
            EmailReceivers = [
                new Monitor.Inputs.MicrosoftCommonEmailReceiverArgs
                {
                Name = "ops-primary-email",
                EmailAddress = args.AlertEmail,
                UseCommonAlertSchema = true,
                },
            ],
            Tags = args.Tags,
        }, childOpts);
        var api5xxAlert = new Monitor.ScheduledQueryRule($"{name}-alert-5xx", new Monitor.ScheduledQueryRuleArgs
        {
            ResourceGroupName = args.ResourceGroupName,
            RuleName = $"alert-langlab-{args.Environment}-5xx-rate",
            Location = args.Location,
            Description = $"LangLab {args.Environment} API 5xx error rate exceeded {args.SloErrorRateThresholdPercent}% over 5m. Inspect operation_Id (traceId) in App Insights.",
            Enabled = true,
            Severity = criticalSeverity,
            EvaluationFrequency = "PT5M",
            WindowSize = "PT5M",
            Scopes = [args.AppInsightsId],
            Criteria = new Monitor.Inputs.ScheduledQueryRuleCriteriaArgs
            {
                AllOf = [
                    new Monitor.Inputs.ConditionArgs
                    {
                    Query = "\n                requests\n                | where timestamp > ago(5m)\n                | summarize total = count(), serverErrors = countif(toint(resultCode) >= 500)\n                | extend errorRatePct = iff(total > 0, (todouble(serverErrors) * 100.0) / todouble(total), 0.0)\n                | where total >= 5\n              ",
                    TimeAggregation = "Maximum",
                    MetricMeasureColumn = "errorRatePct",
                    Operator = "GreaterThan",
                    Threshold = args.SloErrorRateThresholdPercent,
                    FailingPeriods = new Monitor.Inputs.ConditionFailingPeriodsArgs
                    {
                    NumberOfEvaluationPeriods = 1,
                    MinFailingPeriodsToAlert = 1,
                    },
                    },
                ],
            },
            Actions = new Monitor.Inputs.ActionsArgs
            {
                ActionGroups = [actionGroup.Id],
            },
            Tags = args.Tags,
        }, childOpts);
        var apiLatencyAlert = new Monitor.ScheduledQueryRule($"{name}-alert-p95", new Monitor.ScheduledQueryRuleArgs
        {
            ResourceGroupName = args.ResourceGroupName,
            RuleName = $"alert-langlab-{args.Environment}-p95-latency",
            Location = args.Location,
            Description = $"LangLab {args.Environment} API p95 latency exceeded {args.SloP95LatencyMs}ms over 5m.",
            Enabled = true,
            Severity = warningSeverity,
            EvaluationFrequency = "PT5M",
            WindowSize = "PT5M",
            Scopes = [args.AppInsightsId],
            Criteria = new Monitor.Inputs.ScheduledQueryRuleCriteriaArgs
            {
                AllOf = [
                    new Monitor.Inputs.ConditionArgs
                    {
                    Query = "\n                requests\n                | where timestamp > ago(5m)\n                | where name !contains \"/health/\"\n                | summarize p95DurationMs = percentile(duration, 95), total = count()\n                | where total >= 5\n              ",
                    TimeAggregation = "Maximum",
                    MetricMeasureColumn = "p95DurationMs",
                    Operator = "GreaterThan",
                    Threshold = args.SloP95LatencyMs,
                    FailingPeriods = new Monitor.Inputs.ConditionFailingPeriodsArgs
                    {
                    NumberOfEvaluationPeriods = 1,
                    MinFailingPeriodsToAlert = 1,
                    },
                    },
                ],
            },
            Actions = new Monitor.Inputs.ActionsArgs
            {
                ActionGroups = [actionGroup.Id],
            },
            Tags = args.Tags,
        }, childOpts);
        var readinessAlert = new Monitor.ScheduledQueryRule($"{name}-alert-readiness", new Monitor.ScheduledQueryRuleArgs
        {
            ResourceGroupName = args.ResourceGroupName,
            RuleName = $"alert-langlab-{args.Environment}-readiness-fail",
            Location = args.Location,
            Description = $"LangLab {args.Environment} /health/ready failed for more than 2 minutes.",
            Enabled = true,
            Severity = criticalSeverity,
            EvaluationFrequency = "PT5M",
            WindowSize = "PT5M",
            Scopes = [args.AppInsightsId],
            Criteria = new Monitor.Inputs.ScheduledQueryRuleCriteriaArgs
            {
                AllOf = [
                    new Monitor.Inputs.ConditionArgs
                    {
                    Query = "\n                requests\n                | where timestamp > ago(5m)\n                | where url has \"/health/ready\" and success == false\n                | summarize failedProbes = count() by bin(timestamp, 1m)\n              ",
                    TimeAggregation = "Count",
                    Operator = "GreaterThanOrEqual",
                    Threshold = 2,
                    FailingPeriods = new Monitor.Inputs.ConditionFailingPeriodsArgs
                    {
                    NumberOfEvaluationPeriods = 1,
                    MinFailingPeriodsToAlert = 1,
                    },
                    },
                ],
            },
            Actions = new Monitor.Inputs.ActionsArgs
            {
                ActionGroups = [actionGroup.Id],
            },
            Tags = args.Tags,
        }, childOpts);
        var backgroundQueueAlert = new Monitor.ScheduledQueryRule($"{name}-alert-bg-errors", new Monitor.ScheduledQueryRuleArgs
        {
            ResourceGroupName = args.ResourceGroupName,
            RuleName = $"alert-langlab-{args.Environment}-queue-email-errors",
            Location = args.Location,
            Description = $"LangLab {args.Environment} reported repeated email, outbox, or data retention job errors.",
            Enabled = true,
            Severity = warningSeverity,
            EvaluationFrequency = "PT5M",
            WindowSize = "PT10M",
            Scopes = [args.LogAnalyticsId],
            Criteria = new Monitor.Inputs.ScheduledQueryRuleCriteriaArgs
            {
                AllOf = [
                    new Monitor.Inputs.ConditionArgs
                    {
                    Query = "\n                AppExceptions\n                | where TimeGenerated > ago(10m)\n                | where OuterMessage has_any (\"Smtp\", \"Email\", \"Retention\", \"Outbox\", \"DataRetention\")\n                   or ProblemId has_any (\"Smtp\", \"Email\", \"Retention\", \"Outbox\")\n              ",
                    TimeAggregation = "Count",
                    Operator = "GreaterThanOrEqual",
                    Threshold = 3,
                    FailingPeriods = new Monitor.Inputs.ConditionFailingPeriodsArgs
                    {
                    NumberOfEvaluationPeriods = 1,
                    MinFailingPeriodsToAlert = 1,
                    },
                    },
                ],
            },
            Actions = new Monitor.Inputs.ActionsArgs
            {
                ActionGroups = [actionGroup.Id],
            },
            Tags = args.Tags,
        }, childOpts);
        this.ActionGroupId = actionGroup.Id;
        AlertRuleIds = Output.All(api5xxAlert.Id, apiLatencyAlert.Id, readinessAlert.Id, backgroundQueueAlert.Id).Apply(ids => ids.ToArray());
        RegisterOutputs(new Dictionary<string, object?> { { "actionGroupId", ActionGroupId }, { "alertRuleIds", AlertRuleIds } });
    }
}
