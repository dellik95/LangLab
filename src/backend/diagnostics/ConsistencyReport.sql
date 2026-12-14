-- Run against one database with all four module schemas migrated.
-- These are review candidates. An operator must verify the source and revision before any repair.
SET NOCOUNT ON;
DECLARE @now datetimeoffset = SYSUTCDATETIME();
DECLARE @reservationLifetimeMinutes int = 60;

-- Billing projection lag, including accounts created before the first plan outbox message.
WITH Paid AS (
    SELECT UserId, MAX(CASE PlanCode WHEN 'team' THEN 2 WHEN 'premium' THEN 1 ELSE 0 END) AS Tier
    FROM [billing].[Subscriptions]
    WHERE CancellationRequestId IS NULL
      AND (Status IN ('Active','Trialing') OR (Status = 'PastDue' AND GracePeriodEndUtc > @now))
    GROUP BY UserId
), Expected AS (
    SELECT u.Id, u.PlanCode, u.ManualPlanCode, u.ManualPlanUntilUtc, u.BillingPlanRevision,
           p.Revision, p.LatestMessageId,
           CASE paid.Tier WHEN 2 THEN 'team' WHEN 1 THEN 'premium' ELSE 'free' END AS BillingPlan
    FROM [identity].[Users] u
    LEFT JOIN Paid ON paid.UserId = u.Id
    LEFT JOIN [billing].[PlanStates] p ON p.UserId = u.Id
    WHERE u.Status <> 'Deleted'
)
SELECT Id AS UserId, PlanCode, BillingPlan, ManualPlanCode, ManualPlanUntilUtc,
       BillingPlanRevision, Revision, LatestMessageId
FROM Expected
WHERE PlanCode <> BillingPlan OR BillingPlanRevision <> COALESCE(Revision, 0);

-- Protected operations use Identity SQL directly. Compare that projection to the source revision.
SELECT COALESCE(MAX(p.Revision - u.BillingPlanRevision), CONVERT(bigint, 0)) AS MaxPlanRevisionLag
FROM [billing].[PlanStates] p
JOIN [identity].[Users] u ON u.Id = p.UserId
WHERE u.Status <> 'Deleted' AND p.Revision > u.BillingPlanRevision;

SELECT Id AS SubscriptionId, UserId, Status, CancellationRequestId, CancellationAttempts,
       NextCancellationAttemptUtc, GracePeriodEndUtc
FROM [billing].[Subscriptions]
WHERE Status = 'Incomplete' OR (Status = 'PastDue' AND GracePeriodEndUtc <= @now AND GraceExpiredAtUtc IS NULL)
   OR (CancellationRequestId IS NOT NULL AND Status <> 'Canceled');

WITH Credits AS (
    SELECT RelatedInvoiceId, SUM(-CONVERT(bigint, TotalCents)) AS Credited
    FROM [billing].[Invoices] WHERE Kind = 'CreditNote' GROUP BY RelatedInvoiceId
), Originals AS (
    SELECT Id, TotalCents, RefundedCents, ExternalPaymentId,
           COUNT_BIG(*) OVER (PARTITION BY ExternalPaymentId) AS LinkCount
    FROM [billing].[Invoices] WHERE Kind = 'Invoice'
)
SELECT i.Id, i.TotalCents, i.RefundedCents, c.Credited, i.LinkCount
FROM Originals i LEFT JOIN Credits c ON i.Id = c.RelatedInvoiceId
WHERE NULLIF(TRIM(i.ExternalPaymentId),'') IS NULL OR i.LinkCount <> 1
   OR COALESCE(c.Credited,0) <> i.RefundedCents OR i.RefundedCents > i.TotalCents;

SELECT Id, EventType, Status, PendingPlanSubscriptionId, ReconciliationAttempts,
       NextReconciliationAtUtc, RequiresReview
FROM [billing].[WebhookEvents] WHERE Status <> 'Processed'
ORDER BY RequiresReview DESC, NextReconciliationAtUtc, Id;

-- A lost response can leave the intent unbound. Verify in Stripe before starting another checkout.
SELECT i.Id, i.CreatedAtUtc, i.RetryUntilUtc, i.AttemptUntilUtc
FROM [billing].[CheckoutIntents] i
JOIN [billing].[Subscriptions] s ON s.Id = i.Id
WHERE s.CheckoutSessionId IS NULL AND (i.AttemptUntilUtc IS NULL OR i.AttemptUntilUtc <= SYSUTCDATETIME());

-- A discrepancy is not proof of missing rewards. Check retention and the rule version first.
WITH Xp AS (
    SELECT UserId, TargetLanguage, SUM(CONVERT(bigint, Delta)) AS Points,
           COUNT_BIG(CASE WHEN EventType = 'LessonCompleted' THEN 1 END) AS Lessons
    FROM [content].[XpTransactions] GROUP BY UserId, TargetLanguage
), Activity AS (
    SELECT UserId, TargetLanguage, SUM(CONVERT(bigint, DurationSec)) AS SecondsStudied
    FROM [content].[LearningActivities] GROUP BY UserId, TargetLanguage
)
SELECT COALESCE(s.UserId,x.UserId,a.UserId) AS UserId,
       COALESCE(s.TargetLanguage,x.TargetLanguage,a.TargetLanguage) AS TargetLanguage,
       s.TotalXp, x.Points, s.CompletedLessonsCount, x.Lessons, s.TotalStudySeconds, a.SecondsStudied
FROM [content].[UserLanguageStats] s
FULL JOIN Xp x ON x.UserId = s.UserId AND x.TargetLanguage = s.TargetLanguage
FULL JOIN Activity a ON a.UserId = COALESCE(s.UserId,x.UserId)
    AND a.TargetLanguage = COALESCE(s.TargetLanguage,x.TargetLanguage)
WHERE s.UserId IS NULL OR s.TotalXp <> COALESCE(x.Points,0)
   OR s.CompletedLessonsCount <> COALESCE(x.Lessons,0)
   OR s.TotalStudySeconds <> COALESCE(a.SecondsStudied,0);

WITH Profiles AS (
    SELECT UserId, LOWER(TRIM(TargetLanguage)) AS Code, COUNT_BIG(*) AS Profiles
    FROM [identity].[UserLanguageProfiles] GROUP BY UserId, LOWER(TRIM(TargetLanguage))
)
SELECT p.UserId, p.Code, p.Profiles, l.IsEnabled
FROM Profiles p LEFT JOIN [content].[Languages] l ON l.Code = p.Code
WHERE p.Profiles > 1 OR l.Code IS NULL OR l.IsEnabled = 0;

WITH Outstanding AS (
    SELECT UserId, AgentKey, Bucket, SUM(CONVERT(bigint,ReservedTokens)) AS Tokens,
           SUM(ReservedUsd) AS Dollars, MIN(UpdatedAtUtc) AS Oldest
    FROM [ai].[UsageReservations] WHERE State = 'Reserved' GROUP BY UserId, AgentKey, Bucket
)
SELECT COALESCE(q.UserId,r.UserId) AS UserId, COALESCE(q.AgentKey,r.AgentKey) AS AgentKey,
       COALESCE(q.PeriodKey,r.Bucket) AS PeriodKey, q.ReservedTokens, r.Tokens, q.ReservedUsd, r.Dollars, r.Oldest
FROM [ai].[AiQuotas] q FULL JOIN Outstanding r ON q.UserId = r.UserId AND q.AgentKey = r.AgentKey AND q.PeriodKey = r.Bucket
WHERE q.UserId IS NULL OR q.ReservedTokens <> COALESCE(r.Tokens,0) OR q.ReservedUsd <> COALESCE(r.Dollars,0)
   OR q.SpentUsd + q.ReservedUsd > q.MonthlySpendCapUsd OR q.UsedTokens + q.ReservedTokens > q.MonthlyTokenLimit
   OR r.Oldest < DATEADD(minute, -@reservationLifetimeMinutes, @now);

SELECT d.Id AS RequestId, d.OwnerId, m.ModuleName
FROM [identity].[DataRequests] d
CROSS JOIN (VALUES ('ai'), ('content')) AS m(ModuleName)
WHERE d.Type = 'Delete' AND d.Status = 'Completed' AND
    ((m.ModuleName = 'ai' AND NOT EXISTS (SELECT 1 FROM [ai].[ProcessedMessages] p
        WHERE p.MessageId = d.Id AND p.HandlerName = 'ai.user-deletion.v2'))
    OR (m.ModuleName = 'content' AND NOT EXISTS (SELECT 1 FROM [content].[ProcessedMessages] p
        WHERE p.MessageId = d.Id AND p.HandlerName = 'content.user-deletion.v2')));

SELECT Id AS MessageId, OccurredAtUtc, RetryCount, EmailLeaseUntilUtc
FROM [identity].[OutboxMessages]
WHERE ProcessedAtUtc IS NULL AND (Error = 'DeliveryUncertain' OR EmailLeaseUntilUtc <= @now);
