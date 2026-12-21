using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using WeddingManager.Application.DTOs;
using WeddingManager.Domain.Enums;

namespace WeddingManager.Tests.Integration;

public class RolesInvitationsAndMembersIntegrationTests
{
    [Fact]
    public async Task InvitationLifecycle_CreatePreviewRejectEmailMismatchAndAccept_WorksEndToEnd()
    {
        await using var factory = new WeddingManagerApiFactory();
        using var anonClient = factory.CreateClient();

        var owner = await WeddingManagerApiFactory.RegisterUserAsync(anonClient, "owner@example.com", "Owner");
        var other = await WeddingManagerApiFactory.RegisterUserAsync(anonClient, "other@example.com", "Other User");

        using var ownerClient = factory.CreateAuthenticatedClient(owner.Token);
        using var otherClient = factory.CreateAuthenticatedClient(other.Token);

        var weddingId = await WeddingManagerApiFactory.CreateWeddingAsync(ownerClient, "Vineyard Wedding");

        using var createInviteResp = await ownerClient.PostAsJsonAsync(
            $"/api/weddings/{weddingId}/invitations",
            new CreateWeddingInvitationDto
            {
                Email = "guest@example.com",
                Role = WeddingRole.Member
            });
        Assert.Equal(HttpStatusCode.OK, createInviteResp.StatusCode);

        var invite = await createInviteResp.Content.ReadFromJsonAsync<WeddingInvitationDto>();
        Assert.NotNull(invite);
        Assert.False(string.IsNullOrWhiteSpace(invite!.InviteUrl));
        Assert.True(invite.EmailDelivered);

        var sentEmail = Assert.Single(factory.EmailSender.SentEmails);
        Assert.Equal("guest@example.com", sentEmail.ToEmail);

        var rawToken = WeddingManagerApiFactory.ExtractQueryParam(invite.InviteUrl!, "token");

        using var previewBeforeResp = await anonClient.GetAsync($"/api/invitations/preview?token={Uri.EscapeDataString(rawToken)}");
        Assert.Equal(HttpStatusCode.OK, previewBeforeResp.StatusCode);
        var previewBefore = await previewBeforeResp.Content.ReadFromJsonAsync<InvitationPreviewDto>();
        Assert.NotNull(previewBefore);
        Assert.Equal("Pending", previewBefore!.Status);
        Assert.Equal("guest@example.com", previewBefore.InvitedEmail);
        Assert.Equal(WeddingRole.Member, previewBefore.Role);
        Assert.False(previewBefore.HasExistingAccount);

        using var mismatchResp = await otherClient.PostAsJsonAsync("/api/invitations/accept", new AcceptInvitationRequestDto
        {
            Token = rawToken
        });
        Assert.Equal(HttpStatusCode.Forbidden, mismatchResp.StatusCode);
        var mismatchJson = await mismatchResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("forbidden", mismatchJson.GetProperty("errorCode").GetString());

        var guest = await WeddingManagerApiFactory.RegisterUserAsync(anonClient, "guest@example.com", "Guest User");
        using var guestClient = factory.CreateAuthenticatedClient(guest.Token);

        var previewAfter = await anonClient.GetFromJsonAsync<InvitationPreviewDto>(
            $"/api/invitations/preview?token={Uri.EscapeDataString(rawToken)}");
        Assert.NotNull(previewAfter);
        Assert.True(previewAfter!.HasExistingAccount);

        using var acceptResp = await guestClient.PostAsJsonAsync("/api/invitations/accept", new AcceptInvitationRequestDto
        {
            Token = rawToken
        });
        Assert.Equal(HttpStatusCode.OK, acceptResp.StatusCode);
        var accepted = await acceptResp.Content.ReadFromJsonAsync<AcceptInvitationResponseDto>();
        Assert.NotNull(accepted);
        Assert.Equal(weddingId, accepted!.WeddingId);
        Assert.Equal(WeddingRole.Member, accepted.Role);

        using var reacceptResp = await guestClient.PostAsJsonAsync("/api/invitations/accept", new AcceptInvitationRequestDto
        {
            Token = rawToken
        });
        Assert.Equal(HttpStatusCode.Conflict, reacceptResp.StatusCode);
        var reacceptJson = await reacceptResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("conflict", reacceptJson.GetProperty("errorCode").GetString());

        var guestWedding = await guestClient.GetFromJsonAsync<WeddingResponseDto>($"/api/Wedding/GetWeddingById/{weddingId}");
        Assert.NotNull(guestWedding);
        Assert.Equal(WeddingRole.Member, guestWedding!.CurrentUserRole);

        var pending = await ownerClient.GetFromJsonAsync<List<WeddingInvitationDto>>($"/api/weddings/{weddingId}/invitations");
        Assert.NotNull(pending);
        Assert.Empty(pending!);
    }

    [Fact]
    public async Task RolePermissionBoundariesAndLastOwnerProtection_AreEnforced()
    {
        await using var factory = new WeddingManagerApiFactory();
        using var anonClient = factory.CreateClient();

        var owner = await WeddingManagerApiFactory.RegisterUserAsync(anonClient, "owner@example.com", "Owner");
        var partner = await WeddingManagerApiFactory.RegisterUserAsync(anonClient, "partner@example.com", "Partner");
        var member = await WeddingManagerApiFactory.RegisterUserAsync(anonClient, "member@example.com", "Member");

        using var ownerClient = factory.CreateAuthenticatedClient(owner.Token);
        using var partnerClient = factory.CreateAuthenticatedClient(partner.Token);
        using var memberClient = factory.CreateAuthenticatedClient(member.Token);

        var weddingId = await WeddingManagerApiFactory.CreateWeddingAsync(ownerClient, "Palace Wedding");

        using (var addPartner = await ownerClient.PostAsJsonAsync($"/api/weddings/{weddingId}/members", new AddWeddingMemberDto
        {
            Email = partner.User.Email,
            Role = WeddingRole.Partner
        }))
        {
            addPartner.EnsureSuccessStatusCode();
        }

        using (var addMember = await ownerClient.PostAsJsonAsync($"/api/weddings/{weddingId}/members", new AddWeddingMemberDto
        {
            Email = member.User.Email,
            Role = WeddingRole.Member
        }))
        {
            addMember.EnsureSuccessStatusCode();
        }

        // Member permission checks.
        using var memberCreateTaskResp = await memberClient.PostAsJsonAsync(
            $"/api/weddings/{weddingId}/tasks",
            new CreateWeddingTaskDto { Title = "Confirm playlist" });
        Assert.Equal(HttpStatusCode.OK, memberCreateTaskResp.StatusCode);
        var createdTask = await memberCreateTaskResp.Content.ReadFromJsonAsync<TaskResponseDto>();
        Assert.NotNull(createdTask);

        using var memberDeleteTaskResp = await memberClient.DeleteAsync(
            $"/api/weddings/{weddingId}/tasks/{createdTask!.Id}");
        Assert.Equal(HttpStatusCode.Forbidden, memberDeleteTaskResp.StatusCode);

        using var memberBudgetResp = await memberClient.GetAsync($"/api/weddings/{weddingId}/budget");
        Assert.Equal(HttpStatusCode.Forbidden, memberBudgetResp.StatusCode);

        using var memberCreateSupplierResp = await memberClient.PostAsJsonAsync(
            $"/api/weddings/{weddingId}/suppliers/CreateSupplier",
            new CreateSupplierDto { Name = "Florist" });
        Assert.Equal(HttpStatusCode.Forbidden, memberCreateSupplierResp.StatusCode);

        using var memberInviteResp = await memberClient.PostAsJsonAsync(
            $"/api/weddings/{weddingId}/invitations",
            new CreateWeddingInvitationDto { Email = "new@example.com", Role = WeddingRole.Member });
        Assert.Equal(HttpStatusCode.Forbidden, memberInviteResp.StatusCode);

        // Partner hierarchy checks.
        using var partnerPromoteToPlanner = await partnerClient.PutAsJsonAsync(
            $"/api/weddings/{weddingId}/members/{member.User.Id}",
            new UpdateWeddingMemberRoleDto { Role = WeddingRole.Planner });
        Assert.Equal(HttpStatusCode.OK, partnerPromoteToPlanner.StatusCode);

        using var partnerPromoteToOwner = await partnerClient.PutAsJsonAsync(
            $"/api/weddings/{weddingId}/members/{member.User.Id}",
            new UpdateWeddingMemberRoleDto { Role = WeddingRole.Owner });
        Assert.Equal(HttpStatusCode.Forbidden, partnerPromoteToOwner.StatusCode);

        using var partnerInvitePartner = await partnerClient.PostAsJsonAsync(
            $"/api/weddings/{weddingId}/invitations",
            new CreateWeddingInvitationDto { Email = "another-partner@example.com", Role = WeddingRole.Partner });
        Assert.Equal(HttpStatusCode.Forbidden, partnerInvitePartner.StatusCode);

        using var partnerRemoveOwner = await partnerClient.DeleteAsync(
            $"/api/weddings/{weddingId}/members/{owner.User.Id}");
        Assert.Equal(HttpStatusCode.Forbidden, partnerRemoveOwner.StatusCode);

        // Last-owner protection.
        using var ownerDemoteSelf = await ownerClient.PutAsJsonAsync(
            $"/api/weddings/{weddingId}/members/{owner.User.Id}",
            new UpdateWeddingMemberRoleDto { Role = WeddingRole.Partner });
        Assert.Equal(HttpStatusCode.Conflict, ownerDemoteSelf.StatusCode);
        var demoteJson = await ownerDemoteSelf.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("conflict", demoteJson.GetProperty("errorCode").GetString());

        using var ownerRemoveSelf = await ownerClient.DeleteAsync(
            $"/api/weddings/{weddingId}/members/{owner.User.Id}");
        Assert.Equal(HttpStatusCode.Conflict, ownerRemoveSelf.StatusCode);
        var removeJson = await ownerRemoveSelf.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("conflict", removeJson.GetProperty("errorCode").GetString());

        // Promoting a second owner unlocks demoting the original owner.
        using var promoteSecondOwner = await ownerClient.PutAsJsonAsync(
            $"/api/weddings/{weddingId}/members/{partner.User.Id}",
            new UpdateWeddingMemberRoleDto { Role = WeddingRole.Owner });
        Assert.Equal(HttpStatusCode.OK, promoteSecondOwner.StatusCode);

        using var demoteOriginalOwner = await ownerClient.PutAsJsonAsync(
            $"/api/weddings/{weddingId}/members/{owner.User.Id}",
            new UpdateWeddingMemberRoleDto { Role = WeddingRole.Partner });
        Assert.Equal(HttpStatusCode.OK, demoteOriginalOwner.StatusCode);
    }
}
