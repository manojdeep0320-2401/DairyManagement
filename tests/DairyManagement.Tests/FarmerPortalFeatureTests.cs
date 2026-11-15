using System.Text.RegularExpressions;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Core.Security;
using DairyManagement.Data.Identity;
using DairyManagement.Data.Operations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace DairyManagement.Tests;

public sealed class FarmerPortalFeatureTests
{
    [Fact]
    public async Task Invitation_and_verified_otp_create_only_the_invited_farmer_membership()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var farmer = await AddFarmerAsync(fixture, "PORTAL-001", "9000010001");
        var hasher = CreateHasher(); var sms = new CapturingSmsProvider();
        var service = new FarmerPortalAuthenticationService(fixture.Db, fixture.Users, hasher, sms,
            fixture.PortalWriteScope, fixture.TenantContext, NullLogger<FarmerPortalAuthenticationService>.Instance);

        var invitation = await service.IssueInvitationAsync(new FarmerPortalInvitationRequest(farmer.Id), TestContext.Current.CancellationToken);
        fixture.TenantContext.TenantId = null;
        fixture.TenantContext.UserId = null;
        var otp = await service.RequestOtpAsync(new RequestFarmerPortalOtpRequest(null, invitation.InvitationToken, null),
            null, "192.0.2.10", TestContext.Current.CancellationToken);
        var code = ExtractCode(sms.LastMessage);
        var login = await service.VerifyOtpAsync(new VerifyFarmerPortalOtpRequest(otp.ChallengeToken, code),
            null, TestContext.Current.CancellationToken);

        Assert.NotNull(login);
        Assert.Single(login!.Memberships);
        Assert.Equal(farmer.Id, login.Memberships[0].FarmerId);
        Assert.Equal(fixture.Tenant.Id, login.Memberships[0].TenantId);
        Assert.Equal(1, fixture.Db.FarmerPortalAccounts.Count());
        Assert.Equal(1, fixture.Db.FarmerPortalMemberships.IgnoreQueryFilters().Count());
        var portalUser = await fixture.Users.FindByIdAsync(login.IdentityUserId);
        Assert.NotNull(portalUser);
        Assert.True(await fixture.Users.IsInRoleAsync(portalUser!, DairyRoles.FarmerPortal));
    }

    [Fact]
    public async Task Phone_number_alone_does_not_create_or_link_a_portal_account()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        await AddFarmerAsync(fixture, "PORTAL-002", "9000010002");
        var hasher = CreateHasher(); var sms = new CapturingSmsProvider();
        var service = new FarmerPortalAuthenticationService(fixture.Db, fixture.Users, hasher, sms,
            fixture.PortalWriteScope, fixture.TenantContext, NullLogger<FarmerPortalAuthenticationService>.Instance);

        var response = await service.RequestOtpAsync(new RequestFarmerPortalOtpRequest("9000010002", null, null),
            null, "192.0.2.11", TestContext.Current.CancellationToken);

        Assert.False(string.IsNullOrWhiteSpace(response.ChallengeToken));
        Assert.Null(sms.LastMessage);
        Assert.Empty(fixture.Db.FarmerPortalAccounts);
        Assert.Empty(fixture.Db.FarmerPortalMemberships);
    }

    [Fact]
    public async Task Five_invalid_codes_lock_the_challenge_even_when_the_correct_code_is_later_submitted()
    {
        await using var fixture = await IdentityFixture.CreateAsync();
        var farmer = await AddFarmerAsync(fixture, "PORTAL-003", "9000010003");
        var hasher = CreateHasher(); var sms = new CapturingSmsProvider();
        var service = new FarmerPortalAuthenticationService(fixture.Db, fixture.Users, hasher, sms,
            fixture.PortalWriteScope, fixture.TenantContext, NullLogger<FarmerPortalAuthenticationService>.Instance);
        var invitation = await service.IssueInvitationAsync(new FarmerPortalInvitationRequest(farmer.Id), TestContext.Current.CancellationToken);
        var otp = await service.RequestOtpAsync(new RequestFarmerPortalOtpRequest(null, invitation.InvitationToken, null),
            null, "192.0.2.12", TestContext.Current.CancellationToken);
        for (var attempt = 0; attempt < 5; attempt++)
            Assert.Null(await service.VerifyOtpAsync(new VerifyFarmerPortalOtpRequest(otp.ChallengeToken, "111111"),
                null, TestContext.Current.CancellationToken));

        Assert.Null(await service.VerifyOtpAsync(new VerifyFarmerPortalOtpRequest(otp.ChallengeToken, ExtractCode(sms.LastMessage)),
            null, TestContext.Current.CancellationToken));
        Assert.Empty(fixture.Db.FarmerPortalAccounts);
    }

    [Fact]
    public void Settlement_slip_renderer_creates_a_pdf_with_localized_content()
    {
        var now = DateTimeOffset.UtcNow;
        var settlement = new FarmerSettlementDetails(Guid.NewGuid(), Guid.NewGuid(), "દૂધ સહકારી મંડળી", "F-001", "કિસાન",
            new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 10), FarmerSettlementStatus.Finalized,
            250m, 0m, 250m, 0m, 250m, now, now, "", [], [], [], []);

        var pdf = new FarmerPortalSlipRenderer().Render(settlement, "દૂધ સહકારી મંડળી", "F-001",
            0m, 0m, 250m, now, "gu-IN");

        Assert.True(pdf.Length > 1000);
        Assert.StartsWith("%PDF-", System.Text.Encoding.ASCII.GetString(pdf, 0, 5));
    }

    private static async Task<Farmer> AddFarmerAsync(IdentityFixture fixture, string code, string mobile)
    {
        var farmer = new Farmer { TenantId = fixture.Tenant.Id, FarmerCode = code, FullName = "Portal Test Farmer",
            MobileNumber = mobile, Village = "Rampur", District = "Karnal", State = "Haryana", Pincode = "132001",
            RegistrationDate = new DateOnly(2026, 1, 1), CreatedBy = fixture.TenantContext.UserId! };
        fixture.Db.Farmers.Add(farmer);
        await fixture.Db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return farmer;
    }

    private static FarmerPortalOtpHasher CreateHasher()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        { ["FarmerPortal:Otp:HmacKey"] = "portal-test-hmac-key-with-more-than-32-bytes" }).Build();
        return new FarmerPortalOtpHasher(configuration, new TestEnvironment(), NullLogger<FarmerPortalOtpHasher>.Instance);
    }

    private static string ExtractCode(string? message)
    {
        Assert.NotNull(message);
        var match = Regex.Match(message!, @"(?<!\d)\d{6}(?!\d)");
        Assert.True(match.Success, "Expected the test SMS provider to receive a six-digit OTP.");
        return match.Value;
    }

    private sealed class CapturingSmsProvider : IFarmerPortalSmsProvider
    {
        public string? LastMessage { get; private set; }
        public Task<bool> SendAsync(string destinationMobile, string message, CancellationToken ct)
        { LastMessage = message; return Task.FromResult(true); }
    }

    private sealed class TestEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Testing";
        public string ApplicationName { get; set; } = "DairyManagement.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
