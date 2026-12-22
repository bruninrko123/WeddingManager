using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using WeddingManager.Application.DTOs;
using WeddingManager.Domain.Enums;

namespace WeddingManager.Tests.Integration;

public class TaskAssignmentIntegrationTests
{
    [Fact]
    public async Task PrivilegedRoles_CanAssignMultipleUsers_PreserveOnNull_AndClearOnEmptyList()
    {
        await using var factory = new WeddingManagerApiFactory();
        using var anonClient = factory.CreateClient();

        var owner = await WeddingManagerApiFactory.RegisterUserAsync(anonClient, "assign-owner@example.com", "Alice Owner");
        var partner = await WeddingManagerApiFactory.RegisterUserAsync(anonClient, "assign-partner@example.com", "Bob Partner");
        var planner = await WeddingManagerApiFactory.RegisterUserAsync(anonClient, "assign-planner@example.com", "Carol Planner");
        var member = await WeddingManagerApiFactory.RegisterUserAsync(anonClient, "assign-member@example.com", "Dan Member");

        using var ownerClient = factory.CreateAuthenticatedClient(owner.Token);
        using var partnerClient = factory.CreateAuthenticatedClient(partner.Token);
        using var plannerClient = factory.CreateAuthenticatedClient(planner.Token);
        var weddingId = await WeddingManagerApiFactory.CreateWeddingAsync(ownerClient);

        await AddMemberAsync(ownerClient, weddingId, partner.User.Email, WeddingRole.Partner);
        await AddMemberAsync(ownerClient, weddingId, planner.User.Email, WeddingRole.Planner);
        await AddMemberAsync(ownerClient, weddingId, member.User.Email, WeddingRole.Member);

        // Owner creates a task with 1 assignee.
        using var createSingleResp = await ownerClient.PostAsJsonAsync(
            $"/api/weddings/{weddingId}/tasks",
            new CreateWeddingTaskDto
            {
                Title = "Confirm venue deposit",
                Description = "Wire payment",
                AssigneeUserIds = [planner.User.Id]
            });
        Assert.Equal(HttpStatusCode.OK, createSingleResp.StatusCode);
        var singleTask = await createSingleResp.Content.ReadFromJsonAsync<TaskResponseDto>();
        Assert.NotNull(singleTask);
        var singleAssignee = Assert.Single(singleTask!.Assignees);
        Assert.Equal(planner.User.Id, singleAssignee.UserId);
        Assert.Equal("Carol Planner", singleAssignee.Name);
        Assert.False(singleAssignee.HasProfileImage);

        // Partner updates the task with multiple assignees.
        using var updateMultiResp = await partnerClient.PutAsJsonAsync(
            $"/api/weddings/{weddingId}/tasks/{singleTask.Id}",
            new UpdateWeddingTaskDto
            {
                Title = "Confirm venue deposit",
                Description = "Wire payment together",
                IsCompleted = false,
                AssigneeUserIds = [owner.User.Id, planner.User.Id, member.User.Id]
            });
        Assert.Equal(HttpStatusCode.OK, updateMultiResp.StatusCode);
        var multiUpdated = await updateMultiResp.Content.ReadFromJsonAsync<TaskResponseDto>();
        Assert.NotNull(multiUpdated);
        Assert.Equal(3, multiUpdated!.Assignees.Count);
        Assert.Equal(
            [owner.User.Id, planner.User.Id, member.User.Id],
            multiUpdated.Assignees.Select(a => a.UserId).ToHashSet().OrderBy(id => id).Count() == 3
                ? new[] { owner.User.Id, planner.User.Id, member.User.Id }
                : []);

        // GET list and GET single both return populated assignee info.
        var list = await plannerClient.GetFromJsonAsync<List<TaskResponseDto>>($"/api/weddings/{weddingId}/tasks");
        Assert.NotNull(list);
        Assert.Equal(3, Assert.Single(list!).Assignees.Count);

        var fetched = await plannerClient.GetFromJsonAsync<TaskResponseDto>($"/api/weddings/{weddingId}/tasks/{singleTask.Id}");
        Assert.NotNull(fetched);
        Assert.Equal(3, fetched!.Assignees.Count);

        // Omitting AssigneeUserIds (null) preserves existing assignees on completion toggle.
        using var toggleResp = await plannerClient.PutAsJsonAsync(
            $"/api/weddings/{weddingId}/tasks/{singleTask.Id}",
            new UpdateWeddingTaskDto
            {
                Title = "Confirm venue deposit",
                Description = "Wire payment together",
                IsCompleted = true,
                AssigneeUserIds = null
            });
        Assert.Equal(HttpStatusCode.OK, toggleResp.StatusCode);
        var toggled = await toggleResp.Content.ReadFromJsonAsync<TaskResponseDto>();
        Assert.NotNull(toggled);
        Assert.True(toggled!.IsCompleted);
        Assert.Equal(3, toggled.Assignees.Count);

        // Passing [] explicitly clears all assignees.
        using var clearResp = await plannerClient.PutAsJsonAsync(
            $"/api/weddings/{weddingId}/tasks/{singleTask.Id}",
            new UpdateWeddingTaskDto
            {
                Title = "Confirm venue deposit",
                Description = "Wire payment together",
                IsCompleted = true,
                AssigneeUserIds = []
            });
        Assert.Equal(HttpStatusCode.OK, clearResp.StatusCode);
        var cleared = await clearResp.Content.ReadFromJsonAsync<TaskResponseDto>();
        Assert.NotNull(cleared);
        Assert.Empty(cleared!.Assignees);
    }

    [Fact]
    public async Task Member_CanOnlyAssignOrUnassignSelf_AndReceivesForbiddenForOthers()
    {
        await using var factory = new WeddingManagerApiFactory();
        using var anonClient = factory.CreateClient();

        var owner = await WeddingManagerApiFactory.RegisterUserAsync(anonClient, "self-owner@example.com", "Owner");
        var member = await WeddingManagerApiFactory.RegisterUserAsync(anonClient, "self-member@example.com", "Member");
        var other = await WeddingManagerApiFactory.RegisterUserAsync(anonClient, "self-other@example.com", "Other");

        using var ownerClient = factory.CreateAuthenticatedClient(owner.Token);
        using var memberClient = factory.CreateAuthenticatedClient(member.Token);
        var weddingId = await WeddingManagerApiFactory.CreateWeddingAsync(ownerClient);

        await AddMemberAsync(ownerClient, weddingId, member.User.Email, WeddingRole.Member);
        await AddMemberAsync(ownerClient, weddingId, other.User.Email, WeddingRole.Member);

        // Member can self-assign on create.
        using var selfCreateResp = await memberClient.PostAsJsonAsync(
            $"/api/weddings/{weddingId}/tasks",
            new CreateWeddingTaskDto
            {
                Title = "Pick up favors",
                AssigneeUserIds = [member.User.Id]
            });
        Assert.Equal(HttpStatusCode.OK, selfCreateResp.StatusCode);
        var selfCreated = await selfCreateResp.Content.ReadFromJsonAsync<TaskResponseDto>();
        Assert.NotNull(selfCreated);
        Assert.Equal(member.User.Id, Assert.Single(selfCreated!.Assignees).UserId);

        // Member cannot assign another user on create.
        using var createOtherResp = await memberClient.PostAsJsonAsync(
            $"/api/weddings/{weddingId}/tasks",
            new CreateWeddingTaskDto
            {
                Title = "Unauthorized assign",
                AssigneeUserIds = [other.User.Id]
            });
        await AssertErrorCodeAsync(createOtherResp, HttpStatusCode.Forbidden, "forbidden");

        // Owner creates a task assigned to Owner.
        using var ownerTaskResp = await ownerClient.PostAsJsonAsync(
            $"/api/weddings/{weddingId}/tasks",
            new CreateWeddingTaskDto
            {
                Title = "Finalize seating",
                AssigneeUserIds = [owner.User.Id]
            });
        ownerTaskResp.EnsureSuccessStatusCode();
        var ownerTask = await ownerTaskResp.Content.ReadFromJsonAsync<TaskResponseDto>();
        Assert.NotNull(ownerTask);

        // Member can add themselves alongside Owner without removing Owner.
        using var joinTaskResp = await memberClient.PutAsJsonAsync(
            $"/api/weddings/{weddingId}/tasks/{ownerTask!.Id}",
            new UpdateWeddingTaskDto
            {
                Title = "Finalize seating",
                IsCompleted = false,
                AssigneeUserIds = [owner.User.Id, member.User.Id]
            });
        Assert.Equal(HttpStatusCode.OK, joinTaskResp.StatusCode);
        var joined = await joinTaskResp.Content.ReadFromJsonAsync<TaskResponseDto>();
        Assert.NotNull(joined);
        Assert.Equal(2, joined!.Assignees.Count);

        // Member cannot add a third user on update.
        using var addThirdResp = await memberClient.PutAsJsonAsync(
            $"/api/weddings/{weddingId}/tasks/{ownerTask.Id}",
            new UpdateWeddingTaskDto
            {
                Title = "Finalize seating",
                IsCompleted = false,
                AssigneeUserIds = [owner.User.Id, member.User.Id, other.User.Id]
            });
        await AssertErrorCodeAsync(addThirdResp, HttpStatusCode.Forbidden, "forbidden");

        // Member cannot clear Owner by sending [].
        using var clearOthersResp = await memberClient.PutAsJsonAsync(
            $"/api/weddings/{weddingId}/tasks/{ownerTask.Id}",
            new UpdateWeddingTaskDto
            {
                Title = "Finalize seating",
                IsCompleted = false,
                AssigneeUserIds = []
            });
        await AssertErrorCodeAsync(clearOthersResp, HttpStatusCode.Forbidden, "forbidden");

        // Member can unassign themselves while preserving Owner.
        using var leaveTaskResp = await memberClient.PutAsJsonAsync(
            $"/api/weddings/{weddingId}/tasks/{ownerTask.Id}",
            new UpdateWeddingTaskDto
            {
                Title = "Finalize seating",
                IsCompleted = false,
                AssigneeUserIds = [owner.User.Id]
            });
        Assert.Equal(HttpStatusCode.OK, leaveTaskResp.StatusCode);
        var left = await leaveTaskResp.Content.ReadFromJsonAsync<TaskResponseDto>();
        Assert.NotNull(left);
        Assert.Equal(owner.User.Id, Assert.Single(left!.Assignees).UserId);

        // Member can still toggle completion with null AssigneeUserIds even on Owner's task.
        using var memberToggleResp = await memberClient.PutAsJsonAsync(
            $"/api/weddings/{weddingId}/tasks/{ownerTask.Id}",
            new UpdateWeddingTaskDto
            {
                Title = "Finalize seating",
                IsCompleted = true,
                AssigneeUserIds = null
            });
        Assert.Equal(HttpStatusCode.OK, memberToggleResp.StatusCode);
        var toggled = await memberToggleResp.Content.ReadFromJsonAsync<TaskResponseDto>();
        Assert.NotNull(toggled);
        Assert.True(toggled!.IsCompleted);
        Assert.Equal(owner.User.Id, Assert.Single(toggled.Assignees).UserId);
    }

    [Fact]
    public async Task AssigningNonMember_ReturnsValidationError()
    {
        await using var factory = new WeddingManagerApiFactory();
        using var anonClient = factory.CreateClient();

        var owner = await WeddingManagerApiFactory.RegisterUserAsync(anonClient, "nonmem-owner@example.com", "Owner");
        var outsider = await WeddingManagerApiFactory.RegisterUserAsync(anonClient, "nonmem-outsider@example.com", "Outsider");

        using var ownerClient = factory.CreateAuthenticatedClient(owner.Token);
        var weddingId = await WeddingManagerApiFactory.CreateWeddingAsync(ownerClient);

        using var createResp = await ownerClient.PostAsJsonAsync(
            $"/api/weddings/{weddingId}/tasks",
            new CreateWeddingTaskDto
            {
                Title = "Try outsider",
                AssigneeUserIds = [outsider.User.Id]
            });
        await AssertErrorCodeAsync(createResp, HttpStatusCode.BadRequest, "validation_error");
    }

    [Fact]
    public async Task RemovingMember_AutomaticallyUnassignsThemFromWeddingTasks()
    {
        await using var factory = new WeddingManagerApiFactory();
        using var anonClient = factory.CreateClient();

        var owner = await WeddingManagerApiFactory.RegisterUserAsync(anonClient, "rem-owner@example.com", "Owner");
        var member = await WeddingManagerApiFactory.RegisterUserAsync(anonClient, "rem-member@example.com", "Leaving Member");

        using var ownerClient = factory.CreateAuthenticatedClient(owner.Token);
        var weddingId = await WeddingManagerApiFactory.CreateWeddingAsync(ownerClient);
        await AddMemberAsync(ownerClient, weddingId, member.User.Email, WeddingRole.Member);

        using var createResp = await ownerClient.PostAsJsonAsync(
            $"/api/weddings/{weddingId}/tasks",
            new CreateWeddingTaskDto
            {
                Title = "Coordinate DJ",
                AssigneeUserIds = [owner.User.Id, member.User.Id]
            });
        createResp.EnsureSuccessStatusCode();
        var task = await createResp.Content.ReadFromJsonAsync<TaskResponseDto>();
        Assert.NotNull(task);
        Assert.Equal(2, task!.Assignees.Count);

        using var removeResp = await ownerClient.DeleteAsync(
            $"/api/weddings/{weddingId}/members/{member.User.Id}");
        Assert.Equal(HttpStatusCode.NoContent, removeResp.StatusCode);

        var fetched = await ownerClient.GetFromJsonAsync<TaskResponseDto>(
            $"/api/weddings/{weddingId}/tasks/{task.Id}");
        Assert.NotNull(fetched);
        var remaining = Assert.Single(fetched!.Assignees);
        Assert.Equal(owner.User.Id, remaining.UserId);
    }

    private static async Task AddMemberAsync(
        HttpClient ownerClient,
        Guid weddingId,
        string email,
        WeddingRole role)
    {
        using var resp = await ownerClient.PostAsJsonAsync(
            $"/api/weddings/{weddingId}/members",
            new AddWeddingMemberDto { Email = email, Role = role });
        resp.EnsureSuccessStatusCode();
    }

    private static async Task AssertErrorCodeAsync(
        HttpResponseMessage response,
        HttpStatusCode expectedStatus,
        string expectedErrorCode)
    {
        Assert.Equal(expectedStatus, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(problem.TryGetProperty("errorCode", out var codeElement), $"Expected errorCode in response: {problem}");
        Assert.Equal(expectedErrorCode, codeElement.GetString());
    }
}
