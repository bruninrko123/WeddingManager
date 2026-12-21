using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using WeddingManager.Application.DTOs;
using WeddingManager.Domain.Enums;

namespace WeddingManager.Tests.Integration;

public class AuthAndWeddingLifecycleIntegrationTests
{
    [Fact]
    public async Task RegisterLoginAndWeddingCrud_WorksEndToEnd()
    {
        await using var factory = new WeddingManagerApiFactory();
        using var anonClient = factory.CreateClient();

        var registered = await WeddingManagerApiFactory.RegisterUserAsync(
            anonClient,
            "owner@example.com",
            name: "Alice Owner",
            password: "Password123!");

        Assert.False(string.IsNullOrWhiteSpace(registered.Token));
        Assert.Equal("owner@example.com", registered.User.Email);

        using var loginResp = await anonClient.PostAsJsonAsync("/api/auth/login", new LoginRequestDto
        {
            Email = "owner@example.com",
            Password = "Password123!"
        });
        Assert.Equal(HttpStatusCode.OK, loginResp.StatusCode);

        var loggedIn = await loginResp.Content.ReadFromJsonAsync<AuthResponseDto>();
        Assert.NotNull(loggedIn);
        Assert.Equal(registered.User.Id, loggedIn!.User.Id);

        using var ownerClient = factory.CreateAuthenticatedClient(loggedIn.Token);

        using var meResp = await ownerClient.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.OK, meResp.StatusCode);
        var me = await meResp.Content.ReadFromJsonAsync<UserDto>();
        Assert.NotNull(me);
        Assert.Equal("Alice Owner", me!.Name);
        Assert.Equal("owner@example.com", me.Email);

        var initialDate = new DateOnly(2027, 6, 15);
        using var createResp = await ownerClient.PostAsJsonAsync("/api/Wedding/CreateWedding", new CreateWeddingDto
        {
            Name = "Autumn Garden Wedding",
            WeddingDate = initialDate,
            Location = "Sintra"
        });
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var createdJson = await createResp.Content.ReadFromJsonAsync<JsonElement>();
        var weddingId = createdJson.GetProperty("id").GetGuid();

        var allWeddings = await ownerClient.GetFromJsonAsync<List<WeddingResponseDto>>("/api/Wedding/GetAllWeddings");
        Assert.NotNull(allWeddings);
        var listedWedding = Assert.Single(allWeddings!);
        Assert.Equal(weddingId, listedWedding.Id);
        Assert.Equal("Autumn Garden Wedding", listedWedding.Name);
        Assert.Equal(WeddingRole.Owner, listedWedding.CurrentUserRole);

        var fetched = await ownerClient.GetFromJsonAsync<WeddingResponseDto>($"/api/Wedding/GetWeddingById/{weddingId}");
        Assert.NotNull(fetched);
        Assert.Equal(weddingId, fetched!.Id);
        Assert.Equal(initialDate, fetched.WeddingDate);
        Assert.Equal("Sintra", fetched.Location);
        Assert.Equal(WeddingRole.Owner, fetched.CurrentUserRole);

        var updatedDate = new DateOnly(2027, 9, 20);
        using var updateResp = await ownerClient.PutAsJsonAsync($"/api/Wedding/UpdateWedding/{weddingId}", new UpdateWeddingDto
        {
            Name = "Updated Estate Wedding",
            WeddingDate = updatedDate,
            Location = "Porto"
        });
        Assert.Equal(HttpStatusCode.OK, updateResp.StatusCode);

        var updated = await ownerClient.GetFromJsonAsync<WeddingResponseDto>($"/api/Wedding/GetWeddingById/{weddingId}");
        Assert.NotNull(updated);
        Assert.Equal("Updated Estate Wedding", updated!.Name);
        Assert.Equal(updatedDate, updated.WeddingDate);
        Assert.Equal("Porto", updated.Location);

        using var deleteResp = await ownerClient.DeleteAsync($"/api/Wedding/DeleteWedding/{weddingId}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResp.StatusCode);

        var afterDelete = await ownerClient.GetFromJsonAsync<List<WeddingResponseDto>>("/api/Wedding/GetAllWeddings");
        Assert.NotNull(afterDelete);
        Assert.Empty(afterDelete!);

        using var fetchDeletedResp = await ownerClient.GetAsync($"/api/Wedding/GetWeddingById/{weddingId}");
        Assert.Equal(HttpStatusCode.Forbidden, fetchDeletedResp.StatusCode);
    }

    [Fact]
    public async Task WeddingAccessAndDelete_EnforcesOwnerOnlyDeleteAndRoleBoundaries()
    {
        await using var factory = new WeddingManagerApiFactory();
        using var anonClient = factory.CreateClient();

        var owner = await WeddingManagerApiFactory.RegisterUserAsync(anonClient, "owner@example.com", "Owner");
        var partner = await WeddingManagerApiFactory.RegisterUserAsync(anonClient, "partner@example.com", "Partner");
        var member = await WeddingManagerApiFactory.RegisterUserAsync(anonClient, "member@example.com", "Member");
        var outsider = await WeddingManagerApiFactory.RegisterUserAsync(anonClient, "outsider@example.com", "Outsider");

        using var ownerClient = factory.CreateAuthenticatedClient(owner.Token);
        using var partnerClient = factory.CreateAuthenticatedClient(partner.Token);
        using var memberClient = factory.CreateAuthenticatedClient(member.Token);
        using var outsiderClient = factory.CreateAuthenticatedClient(outsider.Token);

        var weddingId = await WeddingManagerApiFactory.CreateWeddingAsync(ownerClient, "Coastal Wedding");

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

        using var outsiderGet = await outsiderClient.GetAsync($"/api/Wedding/GetWeddingById/{weddingId}");
        Assert.Equal(HttpStatusCode.Forbidden, outsiderGet.StatusCode);
        Assert.Equal("application/problem+json", outsiderGet.Content.Headers.ContentType?.MediaType);
        var outsiderJson = await outsiderGet.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("forbidden", outsiderJson.GetProperty("errorCode").GetString());

        using var memberUpdate = await memberClient.PutAsJsonAsync($"/api/Wedding/UpdateWedding/{weddingId}", new UpdateWeddingDto
        {
            Name = "Unauthorized Edit",
            WeddingDate = new DateOnly(2027, 7, 1),
            Location = "Nowhere"
        });
        Assert.Equal(HttpStatusCode.Forbidden, memberUpdate.StatusCode);

        using var memberDelete = await memberClient.DeleteAsync($"/api/Wedding/DeleteWedding/{weddingId}");
        Assert.Equal(HttpStatusCode.Forbidden, memberDelete.StatusCode);

        using var partnerUpdate = await partnerClient.PutAsJsonAsync($"/api/Wedding/UpdateWedding/{weddingId}", new UpdateWeddingDto
        {
            Name = "Partner Updated Wedding",
            WeddingDate = new DateOnly(2027, 7, 10),
            Location = "Cascais"
        });
        Assert.Equal(HttpStatusCode.OK, partnerUpdate.StatusCode);

        using var partnerDelete = await partnerClient.DeleteAsync($"/api/Wedding/DeleteWedding/{weddingId}");
        Assert.Equal(HttpStatusCode.Forbidden, partnerDelete.StatusCode);

        using var ownerDelete = await ownerClient.DeleteAsync($"/api/Wedding/DeleteWedding/{weddingId}");
        Assert.Equal(HttpStatusCode.NoContent, ownerDelete.StatusCode);
    }
}
