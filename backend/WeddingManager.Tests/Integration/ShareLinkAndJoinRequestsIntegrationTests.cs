using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using WeddingManager.Application.DTOs;
using WeddingManager.Domain.Enums;

namespace WeddingManager.Tests.Integration;

public class ShareLinkAndJoinRequestsIntegrationTests
{
    [Fact]
    public async Task ShareLinkLifecycle_EnableGetRotateDisableAndAnonymousPreview_WorksEndToEnd()
    {
        await using var factory = new WeddingManagerApiFactory();
        using var anonClient = factory.CreateClient();

        var owner = await WeddingManagerApiFactory.RegisterUserAsync(anonClient, "owner@example.com", "Owner");
        using var ownerClient = factory.CreateAuthenticatedClient(owner.Token);

        var weddingId = await WeddingManagerApiFactory.CreateWeddingAsync(ownerClient, "Olive Grove Wedding");

        // Initially disabled with no URL.
        var initial = await ownerClient.GetFromJsonAsync<WeddingShareLinkDto>($"/api/weddings/{weddingId}/share-link");
        Assert.NotNull(initial);
        Assert.False(initial!.IsEnabled);
        Assert.Null(initial.ShareUrl);
        Assert.Equal(weddingId, initial.WeddingId);

        // Enable shareable link.
        using var enableResp = await ownerClient.PostAsync($"/api/weddings/{weddingId}/share-link", null);
        Assert.Equal(HttpStatusCode.OK, enableResp.StatusCode);
        var enabled = await enableResp.Content.ReadFromJsonAsync<WeddingShareLinkDto>();
        Assert.NotNull(enabled);
        Assert.True(enabled!.IsEnabled);
        Assert.False(string.IsNullOrWhiteSpace(enabled.ShareUrl));
        Assert.Contains("/join?code=", enabled.ShareUrl, StringComparison.Ordinal);

        // GET returns the exact same copyable URL.
        var fetched = await ownerClient.GetFromJsonAsync<WeddingShareLinkDto>($"/api/weddings/{weddingId}/share-link");
        Assert.NotNull(fetched);
        Assert.True(fetched!.IsEnabled);
        Assert.Equal(enabled.ShareUrl, fetched.ShareUrl);

        var initialCode = WeddingManagerApiFactory.ExtractQueryParam(enabled.ShareUrl!, "code");

        // Anonymous preview exposes only wedding name, active flag, and default language.
        using var previewResp = await anonClient.GetAsync($"/api/join-links/preview?code={Uri.EscapeDataString(initialCode)}");
        Assert.Equal(HttpStatusCode.OK, previewResp.StatusCode);
        var previewJson = await previewResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(previewJson.GetProperty("isActive").GetBoolean());
        Assert.Equal("Olive Grove Wedding", previewJson.GetProperty("weddingName").GetString());
        Assert.Equal("en", previewJson.GetProperty("defaultLanguage").GetString());
        Assert.Equal(3, previewJson.EnumerateObject().Count());

        // Rotate link: old code becomes invalid, new code becomes active.
        using var rotateResp = await ownerClient.PostAsync($"/api/weddings/{weddingId}/share-link", null);
        Assert.Equal(HttpStatusCode.OK, rotateResp.StatusCode);
        var rotated = await rotateResp.Content.ReadFromJsonAsync<WeddingShareLinkDto>();
        Assert.NotNull(rotated);
        Assert.True(rotated!.IsEnabled);
        Assert.NotEqual(enabled.ShareUrl, rotated.ShareUrl);

        var rotatedCode = WeddingManagerApiFactory.ExtractQueryParam(rotated.ShareUrl!, "code");
        Assert.NotEqual(initialCode, rotatedCode);

        var oldPreview = await anonClient.GetFromJsonAsync<ShareLinkPreviewDto>(
            $"/api/join-links/preview?code={Uri.EscapeDataString(initialCode)}");
        Assert.NotNull(oldPreview);
        Assert.False(oldPreview!.IsActive);
        Assert.Equal(string.Empty, oldPreview.WeddingName);

        var stranger = await WeddingManagerApiFactory.RegisterUserAsync(anonClient, "stranger@example.com", "Stranger");
        using var strangerClient = factory.CreateAuthenticatedClient(stranger.Token);

        using var oldCodeRequestResp = await strangerClient.PostAsJsonAsync(
            "/api/join-links/request",
            new SubmitJoinRequestDto { Code = initialCode });
        Assert.Equal(HttpStatusCode.NotFound, oldCodeRequestResp.StatusCode);
        var oldCodeError = await oldCodeRequestResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("share_link_inactive", oldCodeError.GetProperty("errorCode").GetString());

        var newPreview = await anonClient.GetFromJsonAsync<ShareLinkPreviewDto>(
            $"/api/join-links/preview?code={Uri.EscapeDataString(rotatedCode)}");
        Assert.NotNull(newPreview);
        Assert.True(newPreview!.IsActive);
        Assert.Equal("Olive Grove Wedding", newPreview.WeddingName);

        // Disable link.
        using var disableResp = await ownerClient.DeleteAsync($"/api/weddings/{weddingId}/share-link");
        Assert.Equal(HttpStatusCode.NoContent, disableResp.StatusCode);

        var afterDisable = await ownerClient.GetFromJsonAsync<WeddingShareLinkDto>($"/api/weddings/{weddingId}/share-link");
        Assert.NotNull(afterDisable);
        Assert.False(afterDisable!.IsEnabled);
        Assert.Null(afterDisable.ShareUrl);

        var disabledPreview = await anonClient.GetFromJsonAsync<ShareLinkPreviewDto>(
            $"/api/join-links/preview?code={Uri.EscapeDataString(rotatedCode)}");
        Assert.NotNull(disabledPreview);
        Assert.False(disabledPreview!.IsActive);

        using var disabledRequestResp = await strangerClient.PostAsJsonAsync(
            "/api/join-links/request",
            new SubmitJoinRequestDto { Code = rotatedCode });
        Assert.Equal(HttpStatusCode.NotFound, disabledRequestResp.StatusCode);
    }

    [Fact]
    public async Task JoinRequestApprovalWorkflow_EnforcesZeroAccessBeforeApprovalOwnerOnlyReviewAndRoleGrant()
    {
        await using var factory = new WeddingManagerApiFactory();
        using var anonClient = factory.CreateClient();

        var owner = await WeddingManagerApiFactory.RegisterUserAsync(anonClient, "owner@example.com", "Owner");
        var partner = await WeddingManagerApiFactory.RegisterUserAsync(anonClient, "partner@example.com", "Partner");
        var requesterA = await WeddingManagerApiFactory.RegisterUserAsync(anonClient, "planner-req@example.com", "Paula Planner");
        var requesterB = await WeddingManagerApiFactory.RegisterUserAsync(anonClient, "intruder@example.com", "Ivan Intruder");

        using var ownerClient = factory.CreateAuthenticatedClient(owner.Token);
        using var partnerClient = factory.CreateAuthenticatedClient(partner.Token);
        using var requesterAClient = factory.CreateAuthenticatedClient(requesterA.Token);
        using var requesterBClient = factory.CreateAuthenticatedClient(requesterB.Token);

        var weddingId = await WeddingManagerApiFactory.CreateWeddingAsync(ownerClient, "Garden Estate Wedding");

        using (var addPartner = await ownerClient.PostAsJsonAsync($"/api/weddings/{weddingId}/members", new AddWeddingMemberDto
        {
            Email = partner.User.Email,
            Role = WeddingRole.Partner
        }))
        {
            addPartner.EnsureSuccessStatusCode();
        }

        // Enable shareable link as Owner.
        using var enableResp = await ownerClient.PostAsync($"/api/weddings/{weddingId}/share-link", null);
        Assert.Equal(HttpStatusCode.OK, enableResp.StatusCode);
        var shareLink = await enableResp.Content.ReadFromJsonAsync<WeddingShareLinkDto>();
        Assert.NotNull(shareLink?.ShareUrl);
        var code = WeddingManagerApiFactory.ExtractQueryParam(shareLink!.ShareUrl!, "code");

        // Requester A submits join request.
        using var submitAResp = await requesterAClient.PostAsJsonAsync(
            "/api/join-links/request",
            new SubmitJoinRequestDto { Code = code });
        Assert.Equal(HttpStatusCode.OK, submitAResp.StatusCode);
        var submissionA = await submitAResp.Content.ReadFromJsonAsync<JoinRequestSubmissionDto>();
        Assert.NotNull(submissionA);
        Assert.Equal(JoinRequestStatus.Pending, submissionA!.Status);
        Assert.Equal(weddingId, submissionA.WeddingId);
        Assert.Equal("Garden Estate Wedding", submissionA.WeddingName);

        // Duplicate pending request is rejected.
        using var dupAResp = await requesterAClient.PostAsJsonAsync(
            "/api/join-links/request",
            new SubmitJoinRequestDto { Code = code });
        Assert.Equal(HttpStatusCode.Conflict, dupAResp.StatusCode);
        var dupAJson = await dupAResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("request_already_pending", dupAJson.GetProperty("errorCode").GetString());

        // Requester A still has zero access before approval.
        using var preApproveWeddingResp = await requesterAClient.GetAsync($"/api/Wedding/GetWeddingById/{weddingId}");
        Assert.Equal(HttpStatusCode.Forbidden, preApproveWeddingResp.StatusCode);

        using var preApproveTasksResp = await requesterAClient.GetAsync($"/api/weddings/{weddingId}/tasks");
        Assert.Equal(HttpStatusCode.Forbidden, preApproveTasksResp.StatusCode);

        // Non-owner (Partner) is blocked from managing share links and reviewing join requests.
        Assert.Equal(HttpStatusCode.Forbidden, (await partnerClient.GetAsync($"/api/weddings/{weddingId}/share-link")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await partnerClient.PostAsync($"/api/weddings/{weddingId}/share-link", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await partnerClient.DeleteAsync($"/api/weddings/{weddingId}/share-link")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await partnerClient.GetAsync($"/api/weddings/{weddingId}/join-requests")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await partnerClient.PostAsJsonAsync($"/api/weddings/{weddingId}/join-requests/{submissionA.RequestId}/approve", new ApproveJoinRequestDto { Role = WeddingRole.Member })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await partnerClient.PostAsync($"/api/weddings/{weddingId}/join-requests/{submissionA.RequestId}/reject", null)).StatusCode);

        // Owner sees pending request A and approves as Planner.
        var pendingAfterA = await ownerClient.GetFromJsonAsync<List<WeddingJoinRequestDto>>($"/api/weddings/{weddingId}/join-requests");
        Assert.NotNull(pendingAfterA);
        var itemA = Assert.Single(pendingAfterA!);
        Assert.Equal(requesterA.User.Email, itemA.UserEmail);
        Assert.Equal(requesterA.User.Name, itemA.UserName);

        using var approveResp = await ownerClient.PostAsJsonAsync(
            $"/api/weddings/{weddingId}/join-requests/{itemA.Id}/approve",
            new ApproveJoinRequestDto { Role = WeddingRole.Planner });
        Assert.Equal(HttpStatusCode.OK, approveResp.StatusCode);
        var newMember = await approveResp.Content.ReadFromJsonAsync<WeddingMemberDto>();
        Assert.NotNull(newMember);
        Assert.Equal(requesterA.User.Id, newMember!.UserId);
        Assert.Equal(WeddingRole.Planner, newMember.Role);

        // Requester A now has Planner access (wedding + budget).
        var weddingForA = await requesterAClient.GetFromJsonAsync<WeddingResponseDto>($"/api/Wedding/GetWeddingById/{weddingId}");
        Assert.NotNull(weddingForA);
        Assert.Equal(WeddingRole.Planner, weddingForA!.CurrentUserRole);

        using var budgetForAResp = await requesterAClient.GetAsync($"/api/weddings/{weddingId}/budget");
        Assert.Equal(HttpStatusCode.OK, budgetForAResp.StatusCode);

        // Requesting again after becoming a member returns 409 already_member.
        using var alreadyMemberResp = await requesterAClient.PostAsJsonAsync(
            "/api/join-links/request",
            new SubmitJoinRequestDto { Code = code });
        Assert.Equal(HttpStatusCode.Conflict, alreadyMemberResp.StatusCode);
        var alreadyMemberJson = await alreadyMemberResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("already_member", alreadyMemberJson.GetProperty("errorCode").GetString());

        // Requester B submits join request and is rejected by Owner.
        using var submitBResp = await requesterBClient.PostAsJsonAsync(
            "/api/join-links/request",
            new SubmitJoinRequestDto { Code = code });
        Assert.Equal(HttpStatusCode.OK, submitBResp.StatusCode);
        var submissionB = await submitBResp.Content.ReadFromJsonAsync<JoinRequestSubmissionDto>();
        Assert.NotNull(submissionB);

        using var rejectResp = await ownerClient.PostAsync(
            $"/api/weddings/{weddingId}/join-requests/{submissionB!.RequestId}/reject",
            null);
        Assert.Equal(HttpStatusCode.NoContent, rejectResp.StatusCode);

        var pendingAfterReject = await ownerClient.GetFromJsonAsync<List<WeddingJoinRequestDto>>($"/api/weddings/{weddingId}/join-requests");
        Assert.NotNull(pendingAfterReject);
        Assert.Empty(pendingAfterReject!);

        // Rejected user still has zero access.
        using var postRejectWeddingResp = await requesterBClient.GetAsync($"/api/Wedding/GetWeddingById/{weddingId}");
        Assert.Equal(HttpStatusCode.Forbidden, postRejectWeddingResp.StatusCode);
    }
}
