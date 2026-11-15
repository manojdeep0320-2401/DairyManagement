using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;
using DairyManagement.Data.Analytics;
using DairyManagement.Data.Identity;
using Microsoft.EntityFrameworkCore;

namespace DairyManagement.Data.Operations;

public sealed class FarmerPortalSupportService(ApplicationDbContext db, IFarmerPortalAuthenticationService authentication,
    IFarmerPortalOtpHasher otpHasher, IFarmerPortalSmsProvider sms, ITenantContext tenantContext) : IFarmerPortalSupportService
{
    public async Task<FarmerPortalPage<FarmerPortalNotificationItem>> GetNotificationsAsync(Guid sessionId, int page, int pageSize, CancellationToken ct)
    {
        var context = await authentication.GetContextAsync(sessionId, true, ct);
        var account = await db.FarmerPortalAccounts.AsNoTracking().SingleAsync(x => x.Id == context.PortalAccountId, ct);
        var query = db.FarmerPortalNotifications.AsNoTracking().Where(x => x.TenantId == context.TenantId
            && x.FarmerId == context.FarmerId && x.PortalAccountId == context.PortalAccountId && x.MembershipId == context.MembershipId);
        var total = await query.CountAsync(ct); var p = Math.Max(1, page); var s = Math.Clamp(pageSize, 1, 100);
        var rows = await query.OrderByDescending(x => x.CreatedAtUtc).Skip((p - 1) * s).Take(s).ToListAsync(ct);
        return new FarmerPortalPage<FarmerPortalNotificationItem>(rows.Select(x => FarmerPortalQueryService.NotificationText(x, account.PreferredCulture)).ToArray(), p, s, total);
    }

    public async Task MarkNotificationReadAsync(Guid sessionId, Guid notificationId, CancellationToken ct)
    {
        var context = await authentication.GetContextAsync(sessionId, true, ct);
        var row = await db.FarmerPortalNotifications.SingleOrDefaultAsync(x => x.Id == notificationId
            && x.TenantId == context.TenantId && x.FarmerId == context.FarmerId
            && x.PortalAccountId == context.PortalAccountId && x.MembershipId == context.MembershipId, ct);
        if (row is null) throw new KeyNotFoundException();
        row.ReadAtUtc ??= DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateNotificationPreferencesAsync(Guid sessionId, FarmerPortalNotificationPreferenceRequest request, CancellationToken ct)
    {
        var context = await authentication.GetContextAsync(sessionId, true, ct);
        var preferences = await db.FarmerPortalNotificationPreferences.Where(x => x.TenantId == context.TenantId
            && x.FarmerId == context.FarmerId && x.MembershipId == context.MembershipId).ToListAsync(ct);
        foreach (var type in Enum.GetValues<FarmerPortalNotificationType>())
        {
            if (!request.InAppEnabled.TryGetValue(type, out var enabled)) continue;
            var row = preferences.SingleOrDefault(x => x.Type == type);
            if (row is null) db.FarmerPortalNotificationPreferences.Add(new FarmerPortalNotificationPreference
            {
                TenantId = context.TenantId!.Value, FarmerId = context.FarmerId!.Value,
                MembershipId = context.MembershipId!.Value, Type = type, InAppEnabled = enabled, UpdatedAtUtc = DateTimeOffset.UtcNow
            });
            else { row.InAppEnabled = enabled; row.UpdatedAtUtc = DateTimeOffset.UtcNow; }
        }
        await db.SaveChangesAsync(ct);
    }

    public async Task<FarmerPortalPage<FarmerSupportTicketDetails>> GetTicketsAsync(Guid sessionId, int page, int pageSize, CancellationToken ct)
    {
        var context = await authentication.GetContextAsync(sessionId, true, ct);
        var query = db.FarmerSupportTickets.AsNoTracking().Where(x => x.TenantId == context.TenantId
            && x.FarmerId == context.FarmerId && x.PortalAccountId == context.PortalAccountId && x.MembershipId == context.MembershipId);
        var total = await query.CountAsync(ct); var p = Math.Max(1, page); var s = Math.Clamp(pageSize, 1, 100);
        var rows = await query.OrderByDescending(x => x.UpdatedAtUtc).Skip((p - 1) * s).Take(s).ToListAsync(ct);
        var details = new List<FarmerSupportTicketDetails>();
        foreach (var row in rows) details.Add(await ToTicketDetailsAsync(row, ct));
        return new FarmerPortalPage<FarmerSupportTicketDetails>(details, p, s, total);
    }

    public async Task<FarmerPortalPage<FarmerSupportTicketDetails>> GetStaffTicketsAsync(int page, int pageSize,
        FarmerSupportTicketStatus? status, CancellationToken ct)
    {
        if (!tenantContext.IsOwner && !tenantContext.IsManager) throw new UnauthorizedAccessException();
        var tenant = tenantContext.TenantId ?? throw new UnauthorizedAccessException();
        var query = db.FarmerSupportTickets.AsNoTracking().Where(x => x.TenantId == tenant);
        if (status is FarmerSupportTicketStatus selected)
        {
            if (!Enum.IsDefined(selected)) throw new ArgumentException("Choose a valid ticket status.");
            query = query.Where(x => x.Status == selected);
        }
        var total = await query.CountAsync(ct); var p = Math.Max(1, page); var s = Math.Clamp(pageSize, 1, 100);
        var rows = await query.OrderByDescending(x => x.UpdatedAtUtc).Skip((p - 1) * s).Take(s).ToListAsync(ct);
        var details = new List<FarmerSupportTicketDetails>();
        foreach (var row in rows) details.Add(await ToTicketDetailsAsync(row, ct));
        return new FarmerPortalPage<FarmerSupportTicketDetails>(details, p, s, total);
    }

    public async Task<FarmerSupportTicketDetails?> GetStaffTicketAsync(Guid ticketId, CancellationToken ct)
    {
        if (!tenantContext.IsOwner && !tenantContext.IsManager) throw new UnauthorizedAccessException();
        var tenant = tenantContext.TenantId ?? throw new UnauthorizedAccessException();
        var ticket = await db.FarmerSupportTickets.AsNoTracking().SingleOrDefaultAsync(x => x.Id == ticketId && x.TenantId == tenant, ct);
        return ticket is null ? null : await ToTicketDetailsAsync(ticket, ct);
    }

    public async Task<FarmerSupportTicketDetails> CreateTicketAsync(Guid sessionId, FarmerSupportTicketRequest request, CancellationToken ct)
    {
        var context = await authentication.GetContextAsync(sessionId, true, ct);
        var subject = request.Subject.Trim(); var description = request.Description.Trim();
        if (subject.Length is < 4 or > 160 || description.Length is < 10 or > 4000) throw new ArgumentException("Enter a subject and a clear description.");
        var recordType = NormalizeRecordType(request.RelatedRecordType);
        if (request.RelatedRecordId is Guid sourceId)
        {
            if (recordType is null || !await IsFarmerRecordAsync(context, recordType, sourceId, ct))
                throw new UnauthorizedAccessException("The linked record is not part of this dairy and farmer account.");
        }
        else if (recordType is not null) throw new ArgumentException("Choose a linked record or clear the record type.");
        var now = DateTimeOffset.UtcNow;
        var ticket = new FarmerSupportTicket { TenantId = context.TenantId!.Value, FarmerId = context.FarmerId!.Value,
            MembershipId = context.MembershipId!.Value, PortalAccountId = context.PortalAccountId,
            TicketNumber = $"FP-{now:yyMMdd}-{Guid.NewGuid():N}"[..18], Type = request.Type,
            RelatedRecordType = recordType, RelatedRecordId = request.RelatedRecordId, Subject = subject,
            Description = description, Status = FarmerSupportTicketStatus.Open, CreatedAtUtc = now, UpdatedAtUtc = now };
        db.FarmerSupportTickets.Add(ticket);
        db.FarmerSupportTicketMessages.Add(new FarmerSupportTicketMessage { TenantId = ticket.TenantId,
            FarmerId = ticket.FarmerId, TicketId = ticket.Id, AuthorType = FarmerSupportAuthorType.Farmer,
            AuthorIdentityUserId = context.IdentityUserId, Message = description, CreatedAtUtc = now });
        AddStatusHistory(ticket, null, FarmerSupportTicketStatus.Open, context.IdentityUserId, "Ticket created");
        AddSupportOutbox(ticket, context.IdentityUserId, now);
        await db.SaveChangesAsync(ct);
        return await ToTicketDetailsAsync(ticket, ct);
    }

    public async Task<FarmerSupportTicketDetails?> GetTicketAsync(Guid sessionId, Guid ticketId, CancellationToken ct)
    {
        var context = await authentication.GetContextAsync(sessionId, true, ct);
        var ticket = await db.FarmerSupportTickets.AsNoTracking().SingleOrDefaultAsync(x => x.Id == ticketId
            && x.TenantId == context.TenantId && x.FarmerId == context.FarmerId
            && x.PortalAccountId == context.PortalAccountId && x.MembershipId == context.MembershipId, ct);
        return ticket is null ? null : await ToTicketDetailsAsync(ticket, ct);
    }

    public async Task<FarmerSupportTicketDetails> AddFarmerReplyAsync(Guid sessionId, Guid ticketId,
        FarmerSupportTicketMessageRequest request, CancellationToken ct)
    {
        var context = await authentication.GetContextAsync(sessionId, true, ct);
        var ticket = await db.FarmerSupportTickets.SingleOrDefaultAsync(x => x.Id == ticketId && x.TenantId == context.TenantId
            && x.FarmerId == context.FarmerId && x.PortalAccountId == context.PortalAccountId && x.MembershipId == context.MembershipId, ct)
            ?? throw new KeyNotFoundException();
        if (ticket.Status == FarmerSupportTicketStatus.Closed) throw new InvalidOperationException("This support request is closed.");
        var now = DateTimeOffset.UtcNow;
        db.FarmerSupportTicketMessages.Add(new FarmerSupportTicketMessage { TenantId = ticket.TenantId, FarmerId = ticket.FarmerId,
            TicketId = ticket.Id, AuthorType = FarmerSupportAuthorType.Farmer, AuthorIdentityUserId = context.IdentityUserId,
            Message = request.Message.Trim(), CreatedAtUtc = now });
        var old = ticket.Status;
        if (ticket.Status is FarmerSupportTicketStatus.WaitingForFarmer or FarmerSupportTicketStatus.Resolved)
            ticket.Status = FarmerSupportTicketStatus.Open;
        ticket.UpdatedAtUtc = now;
        if (old != ticket.Status) AddStatusHistory(ticket, old, ticket.Status, context.IdentityUserId, "Farmer replied");
        AddSupportOutbox(ticket, context.IdentityUserId, now);
        await db.SaveChangesAsync(ct);
        return await ToTicketDetailsAsync(ticket, ct);
    }

    public async Task<FarmerSupportTicketDetails> AddStaffReplyAsync(Guid ticketId,
        FarmerPortalTicketStaffReplyRequest request, CancellationToken ct)
    {
        if (!tenantContext.IsOwner && !tenantContext.IsManager) throw new UnauthorizedAccessException();
        var tenant = tenantContext.TenantId ?? throw new UnauthorizedAccessException();
        var actor = tenantContext.UserId ?? throw new UnauthorizedAccessException();
        var ticket = await db.FarmerSupportTickets.SingleOrDefaultAsync(x => x.Id == ticketId && x.TenantId == tenant, ct)
            ?? throw new KeyNotFoundException();
        var now = DateTimeOffset.UtcNow;
        db.FarmerSupportTicketMessages.Add(new FarmerSupportTicketMessage { TenantId = tenant, FarmerId = ticket.FarmerId,
            TicketId = ticket.Id, AuthorType = FarmerSupportAuthorType.DairyStaff, AuthorIdentityUserId = actor,
            Message = request.Message.Trim(), CreatedAtUtc = now });
        var old = ticket.Status;
        if (request.NewStatus is FarmerSupportTicketStatus newStatus)
        {
            if (!Enum.IsDefined(newStatus)) throw new ArgumentException("Choose a valid ticket status.");
            ticket.Status = newStatus;
            if (newStatus is FarmerSupportTicketStatus.Resolved or FarmerSupportTicketStatus.Closed) ticket.ResolvedAtUtc = now;
            else ticket.ResolvedAtUtc = null;
        }
        ticket.UpdatedAtUtc = now;
        if (old != ticket.Status) AddStatusHistory(ticket, old, ticket.Status, actor, request.StatusReason?.Trim());
        AddSupportOutbox(ticket, actor, now);
        await db.SaveChangesAsync(ct);
        return await ToTicketDetailsAsync(ticket, ct);
    }

    public async Task<FarmerPortalMobileChangeDetails> RequestMobileChangeAsync(Guid sessionId,
        RequestFarmerPortalMobileChange request, CancellationToken ct)
    {
        var context = await authentication.GetContextAsync(sessionId, true, ct);
        var account = await db.FarmerPortalAccounts.SingleAsync(x => x.Id == context.PortalAccountId, ct);
        var next = FarmerPortalAuthenticationService.NormalizeMobile(request.NewMobileNumber);
        if (next == account.NormalizedMobileNumber) throw new ArgumentException("Enter a different mobile number.");
        if (await db.FarmerPortalAccounts.AnyAsync(x => x.NormalizedMobileNumber == next && x.Id != account.Id, ct))
            throw new InvalidOperationException("This number is already connected to a portal account.");
        var activeRequest = await db.FarmerPortalMobileChangeRequests.AnyAsync(x => x.PortalAccountId == account.Id
            && (x.Status == FarmerPortalMobileChangeStatus.AwaitingVerification || x.Status == FarmerPortalMobileChangeStatus.PendingDairyApproval), ct);
        if (activeRequest) throw new InvalidOperationException("Finish or cancel your current mobile-change request first.");
        var change = new FarmerPortalMobileChangeRequest { PortalAccountId = account.Id,
            CurrentMobileHash = otpHasher.Hash(account.NormalizedMobileNumber), CurrentMobileLast4 = MaskTail(account.NormalizedMobileNumber), NewMobileNumber = next,
            NewMobileNormalized = next, Status = FarmerPortalMobileChangeStatus.AwaitingVerification, CreatedAtUtc = DateTimeOffset.UtcNow };
        db.FarmerPortalMobileChangeRequests.Add(change);
        var challenge = await CreateMobileChallengeAsync(change, request.OldNumberUnavailable
            ? next : account.NormalizedMobileNumber, request.OldNumberUnavailable
            ? FarmerPortalOtpPurpose.ChangeMobileNew : FarmerPortalOtpPurpose.ChangeMobileOld, ct);
        await db.SaveChangesAsync(ct);
        var message = request.OldNumberUnavailable
            ? $"Your new DairyFlow verification code is {challenge.Code}. It expires in 5 minutes."
            : $"Your DairyFlow security code is {challenge.Code}. It expires in 5 minutes.";
        await SafeSendAsync(request.OldNumberUnavailable ? next : account.MobileNumber, message, ct);
        return await MobileChangeDetailsAsync(change, challenge.Token, ct);
    }

    public async Task<FarmerPortalMobileChangeDetails?> CompleteMobileChangeOtpAsync(Guid sessionId,
        VerifyFarmerPortalMobileChangeOtpRequest request, CancellationToken ct)
    {
        var context = await authentication.GetContextAsync(sessionId, true, ct);
        var tokenHash = otpHasher.Hash(request.ChallengeToken);
        var challenge = await db.FarmerPortalOtpChallenges.SingleOrDefaultAsync(x => x.ChallengeTokenHash == tokenHash
            && x.PortalAccountId == context.PortalAccountId && x.MobileChangeRequestId == request.RequestId, ct);
        var now = DateTimeOffset.UtcNow;
        if (challenge is null || challenge.ConsumedAtUtc is not null || challenge.InvalidatedAtUtc is not null
            || challenge.ExpiresAtUtc <= now || challenge.AttemptCount >= challenge.MaxAttempts) return null;
        if (!otpHasher.Verify($"{request.ChallengeToken}:{request.Code}", challenge.OtpHash))
        {
            challenge.AttemptCount++; if (challenge.AttemptCount >= challenge.MaxAttempts) challenge.InvalidatedAtUtc = now;
            await db.SaveChangesAsync(ct); return null;
        }
        var change = await db.FarmerPortalMobileChangeRequests.SingleOrDefaultAsync(x => x.Id == request.RequestId
            && x.PortalAccountId == context.PortalAccountId && x.Status == FarmerPortalMobileChangeStatus.AwaitingVerification, ct);
        if (change is null) return null;
        challenge.ConsumedAtUtc = now;
        if (challenge.Purpose == FarmerPortalOtpPurpose.ChangeMobileOld)
        {
            var account = await db.FarmerPortalAccounts.AsNoTracking().SingleAsync(x => x.Id == context.PortalAccountId, ct);
            if (!otpHasher.Verify(account.NormalizedMobileNumber, challenge.DestinationHash)
                || change.CurrentMobileHash != otpHasher.Hash(account.NormalizedMobileNumber)) return null;
            change.CurrentMobileVerifiedAtUtc = now;
            var next = await CreateMobileChallengeAsync(change, change.NewMobileNormalized, FarmerPortalOtpPurpose.ChangeMobileNew, ct);
            await db.SaveChangesAsync(ct);
            await SafeSendAsync(change.NewMobileNumber, $"Your new DairyFlow verification code is {next.Code}. It expires in 5 minutes.", ct);
            return await MobileChangeDetailsAsync(change, next.Token, ct);
        }
        if (challenge.Purpose != FarmerPortalOtpPurpose.ChangeMobileNew
            || !otpHasher.Verify(change.NewMobileNormalized, challenge.DestinationHash)) return null;
        change.NewMobileVerifiedAtUtc = now;
        change.Status = FarmerPortalMobileChangeStatus.PendingDairyApproval;
        var memberships = await db.FarmerPortalMemberships.IgnoreQueryFilters().Where(x => x.PortalAccountId == context.PortalAccountId
            && x.IsActive && x.Status == FarmerPortalMembershipStatus.Verified).ToListAsync(ct);
        foreach (var membership in memberships)
            db.FarmerPortalMobileChangeApprovals.Add(new FarmerPortalMobileChangeApproval { TenantId = membership.TenantId,
                RequestId = change.Id, MembershipId = membership.Id, Status = FarmerPortalApprovalStatus.Pending });
        await db.SaveChangesAsync(ct);
        return await MobileChangeDetailsAsync(change, null, ct);
    }

    public async Task<FarmerPortalMobileChangeDetails> ReviewMobileChangeAsync(ReviewFarmerPortalMobileChangeRequest request, CancellationToken ct)
    {
        if (!tenantContext.IsOwner) throw new UnauthorizedAccessException("Only the dairy Owner can approve a farmer mobile change.");
        var tenant = tenantContext.TenantId ?? throw new UnauthorizedAccessException();
        var actor = tenantContext.UserId ?? throw new UnauthorizedAccessException();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var approval = await db.FarmerPortalMobileChangeApprovals.SingleOrDefaultAsync(x => x.RequestId == request.RequestId
            && x.TenantId == tenant && x.Status == FarmerPortalApprovalStatus.Pending, ct) ?? throw new KeyNotFoundException();
        var change = await db.FarmerPortalMobileChangeRequests.SingleAsync(x => x.Id == request.RequestId
            && x.Status == FarmerPortalMobileChangeStatus.PendingDairyApproval, ct);
        approval.Status = request.Approve ? FarmerPortalApprovalStatus.Approved : FarmerPortalApprovalStatus.Rejected;
        approval.ReviewedBy = actor; approval.ReviewedAtUtc = DateTimeOffset.UtcNow; approval.Reason = request.Reason.Trim();
        if (!request.Approve)
        {
            change.Status = FarmerPortalMobileChangeStatus.Rejected;
            await db.FarmerPortalMobileChangeApprovals.Where(x => x.RequestId == change.Id && x.Status == FarmerPortalApprovalStatus.Pending)
                .ExecuteUpdateAsync(x => x.SetProperty(y => y.Status, FarmerPortalApprovalStatus.Rejected)
                    .SetProperty(y => y.ReviewedBy, actor).SetProperty(y => y.ReviewedAtUtc, DateTimeOffset.UtcNow)
                    .SetProperty(y => y.Reason, "Another dairy rejected this mobile change."), ct);
        }
        else
        {
            await db.SaveChangesAsync(ct);
            var pending = await db.FarmerPortalMobileChangeApprovals.IgnoreQueryFilters().AnyAsync(x => x.RequestId == change.Id
                && x.Status == FarmerPortalApprovalStatus.Pending, ct);
            if (!pending)
            {
                var account = await db.FarmerPortalAccounts.SingleAsync(x => x.Id == change.PortalAccountId && x.IsActive, ct);
                if (await db.FarmerPortalAccounts.AnyAsync(x => x.Id != account.Id && x.NormalizedMobileNumber == change.NewMobileNormalized, ct))
                    throw new InvalidOperationException("The new mobile number is already connected to another account.");
                var activeMemberships = await db.FarmerPortalMemberships.IgnoreQueryFilters().Where(x => x.PortalAccountId == account.Id
                    && x.IsActive && x.Status == FarmerPortalMembershipStatus.Verified).ToListAsync(ct);
                if (await db.FarmerPortalMobileChangeApprovals.IgnoreQueryFilters().CountAsync(x => x.RequestId == change.Id
                        && x.Status == FarmerPortalApprovalStatus.Approved, ct) != activeMemberships.Count)
                    throw new InvalidOperationException("Every active dairy membership must approve the mobile change.");
                foreach (var membership in activeMemberships)
                {
                    if (await db.Farmers.IgnoreQueryFilters().AnyAsync(x => x.TenantId == membership.TenantId
                            && x.MobileNumber == change.NewMobileNumber && x.Id != membership.FarmerId, ct))
                        throw new InvalidOperationException("The new mobile number is already used by another farmer in an approved dairy.");
                }
                account.MobileNumber = change.NewMobileNumber; account.NormalizedMobileNumber = change.NewMobileNormalized;
                account.MobileVerifiedAtUtc = change.NewMobileVerifiedAtUtc!.Value; account.UpdatedAtUtc = DateTimeOffset.UtcNow;
                change.Status = FarmerPortalMobileChangeStatus.Applied; change.AppliedAtUtc = DateTimeOffset.UtcNow;
                var identity = await db.Users.SingleAsync(x => x.Id == account.IdentityUserId, ct);
                identity.PhoneNumber = change.NewMobileNumber; identity.PhoneNumberConfirmed = true; identity.UpdatedAt = DateTimeOffset.UtcNow;
                var updated = await db.SaveChangesAsync(ct);
                _ = updated;
                foreach (var membership in activeMemberships)
                {
                    await db.Farmers.IgnoreQueryFilters().Where(x => x.TenantId == membership.TenantId && x.Id == membership.FarmerId)
                        .ExecuteUpdateAsync(update => update.SetProperty(x => x.MobileNumber, change.NewMobileNumber)
                            .SetProperty(x => x.UpdatedAt, DateTimeOffset.UtcNow).SetProperty(x => x.UpdatedBy, actor), ct);
                    db.FarmerPortalSecurityEvents.Add(new FarmerPortalSecurityEvent { PortalAccountId = account.Id,
                        TenantId = membership.TenantId, FarmerId = membership.FarmerId, EventType = "MobileChanged",
                        Outcome = "Approved", ActorIdentityUserId = actor, OccurredAtUtc = DateTimeOffset.UtcNow });
                }
                await db.FarmerPortalSessions.Where(x => x.PortalAccountId == account.Id && x.RevokedAtUtc == null)
                    .ExecuteUpdateAsync(x => x.SetProperty(y => y.RevokedAtUtc, DateTimeOffset.UtcNow)
                        .SetProperty(y => y.RevocationReason, "MobileChanged"), ct);
            }
        }
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return await MobileChangeDetailsAsync(change, null, ct);
    }

    public async Task<IReadOnlyList<FarmerPortalMobileChangeDetails>> GetPendingMobileChangesAsync(CancellationToken ct)
    {
        if (!tenantContext.IsOwner && !tenantContext.IsManager) throw new UnauthorizedAccessException();
        var tenant = tenantContext.TenantId ?? throw new UnauthorizedAccessException();
        var ids = await db.FarmerPortalMobileChangeApprovals.AsNoTracking().Where(x => x.TenantId == tenant
                && x.Status == FarmerPortalApprovalStatus.Pending)
            .OrderByDescending(x => x.Id).Select(x => x.RequestId).Take(100).ToListAsync(ct);
        var changes = await db.FarmerPortalMobileChangeRequests.Where(x => ids.Contains(x.Id)
            && x.Status == FarmerPortalMobileChangeStatus.PendingDairyApproval).ToListAsync(ct);
        var result = new List<FarmerPortalMobileChangeDetails>();
        foreach (var change in changes) result.Add(await MobileChangeDetailsAsync(change, null, ct));
        return result;
    }

    public async Task SetPreferredCultureAsync(Guid sessionId, FarmerPortalCultureRequest request, CancellationToken ct)
    {
        var context = await authentication.GetContextAsync(sessionId, false, ct);
        if (request.Culture is not ("en-IN" or "hi-IN" or "gu-IN")) throw new ArgumentException("Choose English, Hindi or Gujarati.");
        var account = await db.FarmerPortalAccounts.SingleAsync(x => x.Id == context.PortalAccountId, ct);
        account.PreferredCulture = request.Culture; account.UpdatedAtUtc = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    private async Task<bool> IsFarmerRecordAsync(FarmerPortalContextDetails ctx, string type, Guid id, CancellationToken ct) => type switch
    {
        "MilkCollection" => await db.MilkCollections.AsNoTracking().AnyAsync(x => x.Id == id && x.TenantId == ctx.TenantId && x.FarmerId == ctx.FarmerId, ct),
        "FarmerSettlement" => await db.FarmerSettlements.AsNoTracking().AnyAsync(x => x.Id == id && x.TenantId == ctx.TenantId && x.FarmerId == ctx.FarmerId, ct),
        "FarmerPayment" => await db.FarmerPayments.AsNoTracking().AnyAsync(x => x.Id == id && x.TenantId == ctx.TenantId && x.FarmerId == ctx.FarmerId, ct),
        "FarmerAdvance" => await db.FarmerAdvances.AsNoTracking().AnyAsync(x => x.Id == id && x.TenantId == ctx.TenantId && x.FarmerId == ctx.FarmerId, ct),
        "InventorySale" => await db.InventorySales.AsNoTracking().AnyAsync(x => x.Id == id && x.TenantId == ctx.TenantId && x.FarmerId == ctx.FarmerId, ct),
        _ => false
    };

    private async Task<FarmerSupportTicketDetails> ToTicketDetailsAsync(FarmerSupportTicket ticket, CancellationToken ct)
    {
        var messages = await db.FarmerSupportTicketMessages.AsNoTracking().Where(x => x.TenantId == ticket.TenantId
                && x.FarmerId == ticket.FarmerId && x.TicketId == ticket.Id).OrderBy(x => x.CreatedAtUtc).Take(200)
            .Join(db.Users.AsNoTracking(), m => m.AuthorIdentityUserId, u => u.Id,
                (m, u) => new FarmerSupportTicketMessageDetails(m.Id, m.AuthorType, u.FullName, m.Message, m.CreatedAtUtc)).ToListAsync(ct);
        var history = await db.FarmerSupportTicketStatusHistory.AsNoTracking().Where(x => x.TenantId == ticket.TenantId
                && x.FarmerId == ticket.FarmerId && x.TicketId == ticket.Id).OrderBy(x => x.ChangedAtUtc).Take(200)
            .Select(x => new FarmerSupportTicketStatusHistoryDetails(x.OldStatus, x.NewStatus, x.ChangedBy, x.Reason, x.ChangedAtUtc)).ToListAsync(ct);
        return new FarmerSupportTicketDetails(ticket.Id, ticket.TicketNumber, ticket.Type, ticket.Status, ticket.Subject,
            ticket.Description, ticket.RelatedRecordType, ticket.RelatedRecordId, ticket.CreatedAtUtc, ticket.UpdatedAtUtc, messages, history);
    }

    private async Task<(string Token, string Code)> CreateMobileChallengeAsync(FarmerPortalMobileChangeRequest change,
        string destination, FarmerPortalOtpPurpose purpose, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow; var token = otpHasher.NewOpaqueToken(); var code = otpHasher.NewCode();
        var destHash = otpHasher.Hash(destination); var recent = await db.FarmerPortalOtpChallenges.AsNoTracking()
            .CountAsync(x => x.DestinationHash == destHash && x.CreatedAtUtc >= now.AddHours(-1), ct);
        if (recent >= 3) throw new InvalidOperationException("OTP resend limit reached. Try again later.");
        db.FarmerPortalOtpChallenges.Add(new FarmerPortalOtpChallenge { ChallengeTokenHash = otpHasher.Hash(token),
            DestinationHash = destHash, OtpHash = otpHasher.Hash($"{token}:{code}"), Purpose = purpose,
            PortalAccountId = change.PortalAccountId, MobileChangeRequestId = change.Id,
            CreatedAtUtc = now, ExpiresAtUtc = now.AddMinutes(5), MaxAttempts = 5 });
        return (token, code);
    }

    private async Task SafeSendAsync(string mobile, string message, CancellationToken ct)
    {
        try { await sms.SendAsync(mobile, message, ct); }
        catch (Exception ex) when (ex is not OperationCanceledException) { /* Delivery remains retryable by the user; secrets and OTP are never logged here. */ }
    }

    private async Task<FarmerPortalMobileChangeDetails> MobileChangeDetailsAsync(FarmerPortalMobileChangeRequest change,
        string? challengeToken, CancellationToken ct)
    {
        var approvals = await db.FarmerPortalMobileChangeApprovals.AsNoTracking().Where(x => x.RequestId == change.Id).ToListAsync(ct);
        return new FarmerPortalMobileChangeDetails(change.Id, change.Status, "******" + change.CurrentMobileLast4,
            "******" + MaskTail(change.NewMobileNumber), approvals.Count(x => x.Status == FarmerPortalApprovalStatus.Pending),
            change.CreatedAtUtc, change.AppliedAtUtc, challengeToken);
    }

    private static string MaskTail(string value) => value.Length >= 4 ? value[^4..] : "****";
    private static string? NormalizeRecordType(string? value) => value?.Trim().ToLowerInvariant() switch
    {
        "milkcollection" => "MilkCollection", "farmersettlement" => "FarmerSettlement", "farmerpayment" => "FarmerPayment",
        "farmeradvance" => "FarmerAdvance", "inventorysale" => "InventorySale", null or "" => null, _ => null
    };

    private void AddStatusHistory(FarmerSupportTicket ticket, FarmerSupportTicketStatus? oldStatus,
        FarmerSupportTicketStatus newStatus, string actor, string? reason)
        => db.FarmerSupportTicketStatusHistory.Add(new FarmerSupportTicketStatusHistory { TenantId = ticket.TenantId,
            FarmerId = ticket.FarmerId, TicketId = ticket.Id, OldStatus = oldStatus, NewStatus = newStatus,
            ChangedBy = actor, Reason = reason, ChangedAtUtc = DateTimeOffset.UtcNow });

    private void AddSupportOutbox(FarmerSupportTicket ticket, string actor, DateTimeOffset now)
        => db.FarmerPortalOutboxEvents.Add(new FarmerPortalOutboxEvent { TenantId = ticket.TenantId, FarmerId = ticket.FarmerId,
            EventKey = $"SupportTicketUpdated:{ticket.Id:N}:{now.UtcTicks}", Type = FarmerPortalNotificationType.SupportTicketUpdated,
            SourceRecordId = ticket.Id, CreatedAtUtc = now });
}
