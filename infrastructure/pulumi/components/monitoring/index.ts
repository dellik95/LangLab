import * as pulumi from "@pulumi/pulumi";
import * as monitor from "@pulumi/azure-native/monitor";

export interface MonitoringArgs {
  environment: string;
  location: string;
  resourceGroupName: pulumi.Input<string>;
  appInsightsId: pulumi.Input<string>;
  logAnalyticsId: pulumi.Input<string>;
  alertEmail: string;
  sloErrorRateThresholdPercent: number;
  sloP95LatencyMs: number;
  tags: Record<string, string>;
}

export class LangLabMonitoring extends pulumi.ComponentResource {
  public readonly actionGroupId: pulumi.Output<string>;
  public readonly alertRuleIds: pulumi.Output<string[]>;

  constructor(name: string, args: MonitoringArgs, opts?: pulumi.ComponentResourceOptions) {
    super("langlab:infra:Monitoring", name, {}, opts);

    const childOpts: pulumi.CustomResourceOptions = { parent: this };
    const isProd = args.environment === "prod";
    const criticalSeverity = isProd ? 1 : 2;
    const warningSeverity = isProd ? 2 : 3;

    // Email-only Action Group (zero extra Azure cost — no paid SMS/voice/Logic App)
    const actionGroup = new monitor.ActionGroup(
      `${name}-ag`,
      {
        resourceGroupName: args.resourceGroupName,
        actionGroupName: `ag-langlab-${args.environment}`,
        groupShortName: `ll${args.environment.slice(0, 8)}`,
        location: "Global",
        enabled: true,
        emailReceivers: [
          {
            name: "ops-primary-email",
            emailAddress: args.alertEmail,
            useCommonAlertSchema: true,
          },
        ],
        tags: args.tags,
      },
      childOpts
    );

    // 1. SLO Alert: HTTP 5xx error rate > threshold% over 5 minutes
    const api5xxAlert = new monitor.ScheduledQueryRule(
      `${name}-alert-5xx`,
      {
        resourceGroupName: args.resourceGroupName,
        ruleName: `alert-langlab-${args.environment}-5xx-rate`,
        location: args.location,
        description: `LangLab ${args.environment} API 5xx error rate exceeded ${args.sloErrorRateThresholdPercent}% over 5m. Inspect operation_Id (traceId) in App Insights.`,
        enabled: true,
        severity: criticalSeverity,
        evaluationFrequency: "PT5M",
        windowSize: "PT5M",
        scopes: [args.appInsightsId],
        criteria: {
          allOf: [
            {
              query: `
                requests
                | where timestamp > ago(5m)
                | summarize total = count(), serverErrors = countif(toint(resultCode) >= 500)
                | extend errorRatePct = iff(total > 0, (todouble(serverErrors) * 100.0) / todouble(total), 0.0)
                | where total >= 5
              `,
              timeAggregation: "Maximum",
              metricMeasureColumn: "errorRatePct",
              operator: "GreaterThan",
              threshold: args.sloErrorRateThresholdPercent,
              failingPeriods: {
                numberOfEvaluationPeriods: 1,
                minFailingPeriodsToAlert: 1,
              },
            },
          ],
        },
        actions: {
          actionGroups: [actionGroup.id],
        },
        tags: args.tags,
      },
      childOpts
    );

    // 2. SLO Alert: API p95 latency > threshold ms over 5 minutes
    const apiLatencyAlert = new monitor.ScheduledQueryRule(
      `${name}-alert-p95`,
      {
        resourceGroupName: args.resourceGroupName,
        ruleName: `alert-langlab-${args.environment}-p95-latency`,
        location: args.location,
        description: `LangLab ${args.environment} API p95 latency exceeded ${args.sloP95LatencyMs}ms over 5m.`,
        enabled: true,
        severity: warningSeverity,
        evaluationFrequency: "PT5M",
        windowSize: "PT5M",
        scopes: [args.appInsightsId],
        criteria: {
          allOf: [
            {
              query: `
                requests
                | where timestamp > ago(5m)
                | where name !contains "/health/"
                | summarize p95DurationMs = percentile(duration, 95), total = count()
                | where total >= 5
              `,
              timeAggregation: "Maximum",
              metricMeasureColumn: "p95DurationMs",
              operator: "GreaterThan",
              threshold: args.sloP95LatencyMs,
              failingPeriods: {
                numberOfEvaluationPeriods: 1,
                minFailingPeriodsToAlert: 1,
              },
            },
          ],
        },
        actions: {
          actionGroups: [actionGroup.id],
        },
        tags: args.tags,
      },
      childOpts
    );

    // 3. SLO Alert: Readiness probe failure > 2 minutes
    const readinessAlert = new monitor.ScheduledQueryRule(
      `${name}-alert-readiness`,
      {
        resourceGroupName: args.resourceGroupName,
        ruleName: `alert-langlab-${args.environment}-readiness-fail`,
        location: args.location,
        description: `LangLab ${args.environment} /health/ready failed for more than 2 minutes.`,
        enabled: true,
        severity: criticalSeverity,
        evaluationFrequency: "PT5M",
        windowSize: "PT5M",
        scopes: [args.appInsightsId],
        criteria: {
          allOf: [
            {
              query: `
                requests
                | where timestamp > ago(5m)
                | where url has "/health/ready" and success == false
                | summarize failedProbes = count() by bin(timestamp, 1m)
              `,
              timeAggregation: "Count",
              operator: "GreaterThanOrEqual",
              threshold: 2,
              failingPeriods: {
                numberOfEvaluationPeriods: 1,
                minFailingPeriodsToAlert: 1,
              },
            },
          ],
        },
        actions: {
          actionGroups: [actionGroup.id],
        },
        tags: args.tags,
      },
      childOpts
    );

    // 4. Operational Alert: Background Email / Outbox / Data Retention errors
    const backgroundQueueAlert = new monitor.ScheduledQueryRule(
      `${name}-alert-bg-errors`,
      {
        resourceGroupName: args.resourceGroupName,
        ruleName: `alert-langlab-${args.environment}-queue-email-errors`,
        location: args.location,
        description: `LangLab ${args.environment} reported repeated email, outbox, or data retention job errors.`,
        enabled: true,
        severity: warningSeverity,
        evaluationFrequency: "PT5M",
        windowSize: "PT10M",
        scopes: [args.logAnalyticsId],
        criteria: {
          allOf: [
            {
              query: `
                AppExceptions
                | where TimeGenerated > ago(10m)
                | where OuterMessage has_any ("Smtp", "Email", "Retention", "Outbox", "DataRetention")
                   or ProblemId has_any ("Smtp", "Email", "Retention", "Outbox")
              `,
              timeAggregation: "Count",
              operator: "GreaterThanOrEqual",
              threshold: 3,
              failingPeriods: {
                numberOfEvaluationPeriods: 1,
                minFailingPeriodsToAlert: 1,
              },
            },
          ],
        },
        actions: {
          actionGroups: [actionGroup.id],
        },
        tags: args.tags,
      },
      childOpts
    );

    this.actionGroupId = actionGroup.id;
    this.alertRuleIds = pulumi.all([
      api5xxAlert.id,
      apiLatencyAlert.id,
      readinessAlert.id,
      backgroundQueueAlert.id,
    ]);

    this.registerOutputs({
      actionGroupId: this.actionGroupId,
      alertRuleIds: this.alertRuleIds,
    });
  }
}
