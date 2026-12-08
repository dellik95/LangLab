-- Run once against an isolated, migrated SQL Server benchmark database.
SET QUOTED_IDENTIFIER ON;
SET XACT_ABORT ON;
IF DB_NAME() NOT LIKE 'LangLab[_]ArchBench[_]%' OR EXISTS (SELECT 1 FROM content.LearningActivities)
    THROW 51000, 'Expected a fresh LangLab_ArchBench_* database', 1;
BEGIN TRANSACTION;
SET NOCOUNT ON;
select top (90000) convert(int,row_number() over(order by (select null))) n into #numbers from sys.all_objects a cross join sys.all_objects b;
declare @utc datetimeoffset=convert(date,sysutcdatetime());
insert into [identity].Users(Id,Email,NormalizedEmail,PasswordHash,Status,CredentialsVersion,FailedLoginCount,CreatedAtUtc)
 select convert(uniqueidentifier,convert(binary(16),n)),concat(n,'@example.invalid'),concat(n,'@EXAMPLE.INVALID'),'unused','Active',1,0,dateadd(day,-n%90,@utc) from #numbers where n<=10000;
insert into content.LearningActivities(Id,UserId,TargetLanguage,Kind,OccurredAtUtc,LocalDate,Timezone,DurationSec,EventId)
 select newid(),convert(uniqueidentifier,convert(binary(16),n%10000+1)),iif(n%5=0,'en','es'),'LessonCompleted',dateadd(day,-n%90,@utc),dateadd(day,-n%90,@utc),'UTC',60,concat('bench-',n) from #numbers;
insert into content.ExerciseSessions(Id,UserId,TargetLanguage,Mode,Status,StartedAtUtc,LastActivityAtUtc,CompletedAtUtc,TotalItems,CorrectItems,ScorePercent,XpAwarded)
 select newid(),convert(uniqueidentifier,convert(binary(16),n%10000+1)),iif(n%5=0,'en','es'),'Mixed','Completed',dateadd(day,-n%90,@utc),dateadd(day,-n%90,@utc),dateadd(day,-n%90,@utc),10,8,80,5 from #numbers where n<=30000;
insert into ai.AiExecutionLogs(Id,UserId,RequestId,AgentKey,Provider,Model,PromptVersion,TargetLanguage,InstructionLocale,LevelCode,InputTokens,OutputTokens,CostUsd,Currency,DurationMs,Status,TraceId,CreatedAtUtc)
 select newid(),convert(uniqueidentifier,convert(binary(16),n%10000+1)),concat('r',n),concat('agent',n%4),'Mock','Mock','1',iif(n%5=0,'en','es'),'uk','A1',100,20,0.001,'USD',100+n%200,'Succeeded',concat('t',n),dateadd(day,-n%90,@utc) from #numbers;
insert into [identity].UserLanguageProfiles(Id,UserId,TargetLanguage,LevelScale,LevelCode,DailyMinutes,OnboardingStep,GoalsJson,InterestsJson,Version,CreatedAtUtc)
 select newid(),convert(uniqueidentifier,convert(binary(16),n)), 'es','CEFR',iif(n%3=0,'A2','A1'),15,'Completed','[]','[]',1,@utc from #numbers where n<=10000;
insert into content.Courses(Id,Slug,TargetLanguage,InstructionLocale,LevelScale,LevelCode,Title,Summary,Status,Version,CreatedAtUtc)
 select convert(uniqueidentifier,convert(binary(16),n)),concat('bench-',n),'es','uk','CEFR','A1',concat('Course ',n),'sample','Published',1,@utc from #numbers where n<=60;
insert into content.Modules(Id,CourseId,Title,Summary,Position,Status,Version,CreatedAtUtc)
 select convert(uniqueidentifier,convert(binary(16),n)),convert(uniqueidentifier,convert(binary(16),n)),'Module','sample',1,'Published',1,@utc from #numbers where n<=60;
insert into content.Lessons(Id,ModuleId,Slug,Title,Summary,TheoryText,ExamplesText,Position,Status,SourceManaged,Version,CreatedAtUtc)
 select convert(uniqueidentifier,convert(binary(16),n)),convert(uniqueidentifier,convert(binary(16),(n-1)/5+1)),concat('lesson-',n),'Lesson','sample','sample','sample',(n-1)%5+1,'Published',0,1,@utc from #numbers where n<=300;
insert into content.CourseEnrollments(Id,UserId,CourseId,StartedAtUtc)
 select newid(),convert(uniqueidentifier,convert(binary(16),n)),convert(uniqueidentifier,convert(binary(16),case when n%101<8 then 1 when n%101<15 then 2 when n%101<21 then 3 when n%101<26 then 4 when n%101<30 then 5 when n%101<33 then 6 else n%54+7 end)),@utc from #numbers where n<=10000;
insert into content.LessonProgresses(Id,UserId,LessonId,ProgressPercent,IsCompleted,StateJson,UpdatedAtUtc)
 select newid(),UserId,convert(uniqueidentifier,convert(binary(16),(convert(int,convert(binary(16),CourseId))-1)*5+1)),100,1,'{}',@utc from content.CourseEnrollments;
insert into billing.Subscriptions(Id,UserId,PlanCode,BillingCycle,Status,Provider,ExternalSubscriptionId,CurrentPeriodStartUtc,CurrentPeriodEndUtc,CancelAtPeriodEnd,CreatedAtUtc,UpdatedAtUtc)
 select newid(),convert(uniqueidentifier,convert(binary(16),n)),'Premium','Monthly','Active','Test',concat('bench-',n),@utc,dateadd(month,1,@utc),0,@utc,@utc from #numbers where n<=1000;
insert into billing.Invoices(Id,InvoiceNumber,Kind,UserId,PlanCode,Currency,SubtotalCents,VatRatePercent,VatAmountCents,TotalCents,CountryCode,CustomerName,CustomerEmail,Status,IsPiiAnonymized,IssuedAtUtc)
 select newid(),concat('test-',n),'Invoice',convert(uniqueidentifier,convert(binary(16),n%1000+1)),'Premium','EUR',1000,20,200,1200,'ES','Fixture','fixture@example.invalid','Paid',0,dateadd(day,-n%90,@utc) from #numbers where n<=3000;

COMMIT TRANSACTION;
