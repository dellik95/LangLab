using LangLab.Identity.Application.Features.Security.ExternalLogins;
using LangLab.Identity.Application.Features.Security.Mfa;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Identity.Application.Common.Abstractions;
using LangLab.Identity.Application.Features.Security;
using LangLab.Identity.Application.Features.Sessions;
using LangLab.Identity.Application.Features.SystemOps;
using LangLab.Identity.Domain.Entities;
using Xunit;

namespace LangLab.Identity.Tests;

public sealed class AccountSecurityAndSystemOperationsTests
{
    private sealed class FakeClock(DateTimeOffset now) : IClock
    {
        public DateTimeOffset UtcNow { get; set; } = now;
    }

    private sealed class FakeHasher : IPasswordHasherService
    {
        public string HashPassword(string password) => $"HASH:{password}";
        public bool VerifyPassword(string passwordHash, string providedPassword) => passwordHash == $"HASH:{providedPassword}";
    }

    private sealed class FakeCrypto : ICryptoTokenService
    {
        public string GenerateOpaqueToken() => Guid.NewGuid().ToString("N");
        public string ComputeSha256Hex(string input) => LangLab.BuildingBlocks.Domain.Helpers.HashingHelpers.Sha256Hex(input);
    }

    private sealed class FakeJwt : IJwtTokenService
    {
        public IssuedAccessToken IssueAccessToken(User user, IReadOnlyList<string> roles, Guid? sessionFamilyId = null) =>
            new("jwt-token", DateTimeOffset.UtcNow.AddMinutes(15));
    }

    private sealed class InMemoryMfaRepo : IMfaRepository, IExternalLoginRepository
    {
        public List<User> Users { get; } = [];
        public List<MfaCredential> Creds { get; } = [];
        public List<MfaRecoveryCode> Codes { get; } = [];
        public List<MfaLoginChallenge> Challenges { get; } = [];
        public List<ExternalLogin> ExternalLogins { get; } = [];
        public List<OidcAuthState> States { get; } = [];
        public List<AuditEntry> Audits { get; } = [];
        public HashSet<string> EnabledFlags { get; } = ["oidc.google.enabled"];

        public Task<User?> FindUserAsync(Guid userId, CancellationToken ct) => Task.FromResult(Users.FirstOrDefault(u => u.Id == userId));
        public Task<User?> FindUserByNormalizedEmailAsync(string normalizedEmail, CancellationToken ct) => Task.FromResult(Users.FirstOrDefault(u => u.NormalizedEmail == normalizedEmail));
        public Task AddVerifiedExternalUserAsync(User user, Guid studentRoleId, CancellationToken ct) { Users.Add(user); return Task.CompletedTask; }
        public Task<MfaCredential?> FindMfaCredentialAsync(Guid userId, CancellationToken ct) => Task.FromResult(Creds.FirstOrDefault(c => c.UserId == userId));
        public Task AddMfaCredentialAsync(MfaCredential credential, CancellationToken ct) { Creds.Add(credential); return Task.CompletedTask; }
        public Task<IReadOnlyList<MfaRecoveryCode>> ListRecoveryCodesAsync(Guid userId, CancellationToken ct) => Task.FromResult<IReadOnlyList<MfaRecoveryCode>>(Codes.Where(c => c.UserId == userId).ToList());
        public Task ReplaceRecoveryCodesAsync(Guid userId, IReadOnlyList<MfaRecoveryCode> newCodes, CancellationToken ct) { Codes.RemoveAll(c => c.UserId == userId); Codes.AddRange(newCodes); return Task.CompletedTask; }
        public Task AddLoginChallengeAsync(MfaLoginChallenge challenge, CancellationToken ct) { Challenges.Add(challenge); return Task.CompletedTask; }
        public Task<MfaLoginChallenge?> FindLoginChallengeByHashAsync(string tokenHash, CancellationToken ct) => Task.FromResult(Challenges.FirstOrDefault(c => c.ChallengeTokenHash == tokenHash));
        public Task<IReadOnlyList<ExternalLogin>> ListExternalLoginsAsync(Guid userId, CancellationToken ct) => Task.FromResult<IReadOnlyList<ExternalLogin>>(ExternalLogins.Where(e => e.UserId == userId).ToList());
        public Task<ExternalLogin?> FindExternalLoginByIssuerSubjectAsync(string issuer, string subject, CancellationToken ct) => Task.FromResult(ExternalLogins.FirstOrDefault(e => e.Issuer == issuer && e.Subject == subject));
        public Task<ExternalLogin?> FindExternalLoginByIdAsync(Guid id, CancellationToken ct) => Task.FromResult(ExternalLogins.FirstOrDefault(e => e.Id == id));
        public Task AddExternalLoginAsync(ExternalLogin login, CancellationToken ct) { ExternalLogins.Add(login); return Task.CompletedTask; }
        public void RemoveExternalLogin(ExternalLogin login) => ExternalLogins.Remove(login);
        public Task AddOidcStateAsync(OidcAuthState state, CancellationToken ct) { States.Add(state); return Task.CompletedTask; }
        public Task<OidcAuthState?> FindOidcStateAsync(string state, CancellationToken ct) => Task.FromResult(States.FirstOrDefault(s => s.State == state));
        public Task<bool> IsFeatureFlagEnabledAsync(string key, CancellationToken ct) => Task.FromResult(EnabledFlags.Contains(key));
        public Task AddAuditEntryAsync(AuditEntry entry, CancellationToken ct) { Audits.Add(entry); return Task.CompletedTask; }
        public Task SaveChangesAsync(CancellationToken ct) => Task.CompletedTask;
    }

    private sealed class InMemorySessionRepo(List<User> users) : ISessionRepository
    {
        public Task<User?> FindUserWithAuthDataByEmailAsync(string normalizedEmail, CancellationToken cancellationToken = default) => Task.FromResult(users.FirstOrDefault(u => u.NormalizedEmail == normalizedEmail));
        public Task<User?> FindUserWithAuthDataByIdAsync(Guid userId, CancellationToken cancellationToken = default) => Task.FromResult(users.FirstOrDefault(u => u.Id == userId));
        public Task<RefreshSession?> FindRefreshSessionByTokenHashAsync(string tokenHash, CancellationToken cancellationToken = default) => Task.FromResult<RefreshSession?>(null);
        public Task<RefreshSession?> FindSessionByIdAsync(Guid sessionId, CancellationToken cancellationToken = default) => Task.FromResult<RefreshSession?>(null);
        public Task<IReadOnlyList<RefreshSession>> FindSessionsByFamilyIdAsync(Guid familyId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<RefreshSession>>([]);
        public Task<IReadOnlyList<RefreshSession>> FindActiveSessionsByUserIdAsync(Guid userId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<RefreshSession>>([]);
        public Task AddRefreshSessionAsync(RefreshSession session, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task SaveChangesAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class InMemorySystemOpsRepo : ISystemOpsRepository
    {
        public List<SystemSetting> Settings { get; } = [];
        public List<FeatureFlag> Flags { get; } = [];
        public List<SystemJobRun> Jobs { get; } = [];
        public List<AuditEntry> Audits { get; } = [];

        public Task<IReadOnlyList<SystemSetting>> ListSettingsAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<SystemSetting>>(Settings.ToList());
        public Task<SystemSetting?> FindSettingAsync(string key, CancellationToken ct) => Task.FromResult(Settings.FirstOrDefault(s => s.Key == key));
        public Task AddSettingAsync(SystemSetting setting, CancellationToken ct) { Settings.Add(setting); return Task.CompletedTask; }
        public Task<IReadOnlyList<FeatureFlag>> ListFeatureFlagsAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<FeatureFlag>>(Flags.ToList());
        public Task<FeatureFlag?> FindFeatureFlagAsync(string key, CancellationToken ct) => Task.FromResult(Flags.FirstOrDefault(f => f.Key == key));
        public Task AddFeatureFlagAsync(FeatureFlag flag, CancellationToken ct) { Flags.Add(flag); return Task.CompletedTask; }
        public Task<IReadOnlyList<SystemJobRun>> ListJobRunsAsync(int limit, CancellationToken ct) => Task.FromResult<IReadOnlyList<SystemJobRun>>(Jobs.Take(limit).ToList());
        public Task<SystemJobRun?> FindJobRunAsync(Guid id, CancellationToken ct) => Task.FromResult(Jobs.FirstOrDefault(j => j.Id == id));
        public Task<bool> HasSucceededJobForBusinessKeyAsync(string businessKey, CancellationToken ct) => Task.FromResult(Jobs.Any(j => j.BusinessKey == businessKey && j.Status == "Succeeded"));
        public Task<bool> CanRetryEmailAsync(Guid id, CancellationToken ct) => Task.FromResult(true);
        public Task<bool> TrySaveChangesAsync(CancellationToken ct) => Task.FromResult(true);
        public Task AddJobRunAsync(SystemJobRun run, CancellationToken ct) { Jobs.Add(run); return Task.CompletedTask; }
        public Task AddAuditEntryAsync(AuditEntry entry, CancellationToken ct) { Audits.Add(entry); return Task.CompletedTask; }
        public Task SaveChangesAsync(CancellationToken ct) => Task.CompletedTask;
    }

    [Fact]
    public void TotpHelper_Rfc6238_GeneratesAndVerifiesWithinDriftWindow()
    {
        var now = new DateTimeOffset(2026, 12, 6, 12, 0, 0, TimeSpan.Zero);
        var secret = TotpHelper.GenerateSecretBase32();
        var code = TotpHelper.ComputeCode(secret, now);

        Assert.Equal(6, code.Length);
        Assert.True(TotpHelper.VerifyCode(secret, code, now));
        Assert.True(TotpHelper.VerifyCode(secret, code, now.AddSeconds(30))); // ±1 step tolerance
        Assert.False(TotpHelper.VerifyCode(secret, "000000", now.AddHours(2)));
    }

    [Fact]
    public async Task MfaAndOidc_EnforcesValidTotp_SingleUseRecoveryCode_AndOidcStateCheck()
    {
        var now = new DateTimeOffset(2026, 12, 6, 12, 0, 0, TimeSpan.Zero);
        var clock = new FakeClock(now);
        var repo = new InMemoryMfaRepo();
        var user = User.Register(BuildingBlocks.Domain.ValueObjects.Email.FromTrusted("sec@langlab.local"), "HASH:StrongPass1!", "Sec User", "uk", "es");
        user.ConfirmEmail(now);
        repo.Users.Add(user);

        var sessions = new InMemorySessionRepo(repo.Users);
        var verifyMfaLoginCommand = new VerifyMfaLoginCommandHandler(repo, sessions, new FakeCrypto(), new FakeJwt(), clock);
        var beginMfaEnrollmentCommand = new BeginMfaEnrollmentCommandHandler(repo, new FakeHasher(), clock);
        var confirmMfaEnrollmentCommand = new ConfirmMfaEnrollmentCommandHandler(repo, clock);
        var tryCreateChallengeIfMfaEnabledCommand = new TryCreateChallengeIfMfaEnabledCommandHandler(repo, clock);
        var startExternalOidcCommand = new StartExternalOidcCommandHandler(repo, clock);
        var completeExternalLinkCallbackCommand = new CompleteExternalLinkCallbackCommandHandler(repo, clock);
        var completeExternalLoginCommand = new CompleteExternalLoginCommandHandler(repo, sessions, new FakeHasher(), new FakeCrypto(), new FakeJwt(), clock, tryCreateChallengeIfMfaEnabledCommand);

        var missingChallenge = await verifyMfaLoginCommand.HandleAsync(new VerifyMfaLoginRequest(" ", "123456"), "Edge", "127.0.0.1");
        Assert.IsType<ValidationFailure>(Assert.IsType<DomainFailure>(missingChallenge.Value).Value);

        // Enroll requires current password
        var setup = (MfaEnrollSetupDto)(await beginMfaEnrollmentCommand.HandleAsync(user.Id, new BeginMfaEnrollRequest("StrongPass1!"))).Value!;
        var invalidConfirm = await confirmMfaEnrollmentCommand.HandleAsync(user.Id, new ConfirmMfaEnrollRequest("999999"), "tr-1");
        Assert.IsType<DomainFailure>(invalidConfirm.Value);

        // Valid TOTP activates MFA and produces 10 recovery codes
        var validCode = TotpHelper.ComputeCode(setup.SecretBase32, now);
        var confirmed = (MfaEnabledResultDto)(await confirmMfaEnrollmentCommand.HandleAsync(user.Id, new ConfirmMfaEnrollRequest(validCode), "tr-2")).Value!;
        Assert.True(confirmed.IsEnabled);
        Assert.Equal(10, confirmed.RecoveryCodes.Count);

        // Recovery code works once, fails on second use
        var challenge1 = await tryCreateChallengeIfMfaEnabledCommand.HandleAsync(user.Id, false, CancellationToken.None);
        Assert.NotNull(challenge1);
        var okLogin = await verifyMfaLoginCommand.HandleAsync(new VerifyMfaLoginRequest(challenge1!, confirmed.RecoveryCodes[0]), "Edge", "127.0.0.1");
        Assert.IsType<AuthTokenPair>(okLogin.Value);

        var challenge2 = await tryCreateChallengeIfMfaEnabledCommand.HandleAsync(user.Id, false, CancellationToken.None);
        var reuseRecovery = await verifyMfaLoginCommand.HandleAsync(new VerifyMfaLoginRequest(challenge2!, confirmed.RecoveryCodes[0]), "Edge", "127.0.0.1");
        Assert.IsType<DomainFailure>(reuseRecovery.Value);

        // OIDC bad state is rejected without linking
        var start = (OidcStartResponse)(await startExternalOidcCommand.HandleAsync("google", user.Id)).Value!;
        var badState = await completeExternalLinkCallbackCommand.HandleAsync("google", user.Id, new OidcCallbackRequest("wrong-state", start.Nonce, "sub-1", "g@x.com"), "tr-3");
        Assert.IsType<DomainFailure>(badState.Value);
        Assert.Empty(repo.ExternalLogins);

        // Valid OIDC callback links once; duplicate (Issuer, Subject) is rejected
        var linked = (ExternalLoginDto)(await completeExternalLinkCallbackCommand.HandleAsync("google", user.Id, new OidcCallbackRequest(start.State, start.Nonce, "sub-1", "g@x.com"), "tr-4")).Value!;
        Assert.Equal("google", linked.Provider);

        var start2 = (OidcStartResponse)(await startExternalOidcCommand.HandleAsync("google", user.Id)).Value!;
        var dup = await completeExternalLinkCallbackCommand.HandleAsync("google", user.Id, new OidcCallbackRequest(start2.State, start2.Nonce, "sub-1", "g@x.com"), "tr-5");
        var dupFail = Assert.IsType<DomainFailure>(dup.Value);
        Assert.IsType<ConflictFailure>(dupFail.Value);

        // Google Login for a brand-new user auto-provisions verified Student & issues tokens
        var loginStart = (OidcStartResponse)(await startExternalOidcCommand.HandleAsync("google", initiatingUserId: null)).Value!;
        var googleLogin = await completeExternalLoginCommand.HandleAsync(
            "google",
            loginStart.State,
            new VerifiedExternalIdentity("google", "sub-new-user", "newgoogle@langlab.local", "Olena Google", true),
            "Chrome",
            "127.0.0.1",
            "tr-6");
        var loginPair = Assert.IsType<AuthTokenPair>(googleLogin.Value);
        Assert.False(loginPair.MfaRequired);
        Assert.Equal("newgoogle@langlab.local", loginPair.User.Email);

        // Google Login for a user with MFA enabled MUST require MFA challenge (never bypass!)
        var mfaLoginStart = (OidcStartResponse)(await startExternalOidcCommand.HandleAsync("google", initiatingUserId: null)).Value!;
        var mfaGoogleLogin = await completeExternalLoginCommand.HandleAsync(
            "google",
            mfaLoginStart.State,
            new VerifiedExternalIdentity("google", "sub-1", "sec@langlab.local", "Sec User", true),
            "Chrome",
            "127.0.0.1",
            "tr-7");
        var mfaPair = Assert.IsType<AuthTokenPair>(mfaGoogleLogin.Value);
        Assert.True(mfaPair.MfaRequired);
        Assert.False(string.IsNullOrWhiteSpace(mfaPair.MfaChallengeToken));
    }

    [Fact]
    public async Task SystemOps_MasksSecrets_EnforcesOptimisticVersion_WritesAudit_AndIdempotentJobRetry()
    {
        var now = new DateTimeOffset(2026, 12, 6, 12, 0, 0, TimeSpan.Zero);
        var clock = new FakeClock(now);
        var repo = new InMemorySystemOpsRepo();
        var editable = new EditableSettingsOptions { Keys = ["test.secret", "test.value"] };
        var listSettingsCommand = new ListSettingsCommandHandler(editable, repo);
        var updateSettingCommand = new UpdateSettingCommandHandler(editable, repo, clock);
        var listSystemJobsCommand = new ListSystemJobsCommandHandler(repo);
        var retryJobCommand = new RetryJobCommandHandler(repo, clock);
        var adminId = Guid.CreateVersion7();

        Assert.Empty(await listSettingsCommand.HandleAsync());
        Assert.Empty(await listSystemJobsCommand.HandleAsync());
        await repo.AddSettingAsync(SystemSetting.Create("test.secret", "Test", "hidden", true, now), default);
        await repo.AddSettingAsync(SystemSetting.Create("test.value", "Test", "100", false, now), default);
        var settings = await listSettingsCommand.HandleAsync();
        var secretSetting = settings.Single(s => s.IsSecret);
        Assert.Equal(SystemDefaults.MaskedSecretValue, secretSetting.DisplayValue);
        var masked = await updateSettingCommand.HandleAsync("test.secret",
            new UpdateSystemSettingRequest(secretSetting.DisplayValue, ExpectedVersion: 1), adminId, "masked");
        Assert.IsType<ValidationFailure>(Assert.IsType<DomainFailure>(masked.Value).Value);
        var oversized = await updateSettingCommand.HandleAsync("test.value",
            new UpdateSystemSettingRequest(new string('x', SystemSetting.TypedValueMaxLength + 1), ExpectedVersion: 1), adminId, "oversized");
        Assert.IsType<ValidationFailure>(Assert.IsType<DomainFailure>(oversized.Value).Value);
        Assert.Equal("hidden", repo.Settings.Single(s => s.IsSecret).TypedValue);

        // Optimistic version mismatch returns Conflict
        var stale = await updateSettingCommand.HandleAsync("test.value", new UpdateSystemSettingRequest("30000", ExpectedVersion: 99), adminId, "tr-1");
        Assert.IsType<ConflictFailure>(Assert.IsType<DomainFailure>(stale.Value).Value);

        // Valid update increments version & writes audit entry
        var updated = (SystemSettingDto)(await updateSettingCommand.HandleAsync("test.value", new UpdateSystemSettingRequest("30000", ExpectedVersion: 1), adminId, "tr-2")).Value!;
        Assert.Equal(2, updated.Version);
        Assert.Single(repo.Audits);

        var messageId = Guid.NewGuid();
        await repo.AddJobRunAsync(SystemJobRun.Create(SystemJobRun.EmailDelivery, $"email:{messageId:N}",
            "notifications", "Failed", 5, "Timeout", "trace", now, now, messageId), default);
        var jobs = await listSystemJobsCommand.HandleAsync();
        var failedJob = jobs.Single(j => j.Status == "Failed");
        var retry1 = (RetryJobResultDto)(await retryJobCommand.HandleAsync(failedJob.Id, adminId, "tr-3")).Value!;
        Assert.False(retry1.WasIdempotentNoOp);
        Assert.Equal("Queued", retry1.Status);

        var retry2 = (RetryJobResultDto)(await retryJobCommand.HandleAsync(failedJob.Id, adminId, "tr-4")).Value!;
        Assert.True(retry2.WasIdempotentNoOp);
    }
}
