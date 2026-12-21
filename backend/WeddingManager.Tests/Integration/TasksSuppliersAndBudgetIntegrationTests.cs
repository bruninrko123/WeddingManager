using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using WeddingManager.Application.DTOs;
using WeddingManager.Domain.Enums;

namespace WeddingManager.Tests.Integration;

public class TasksSuppliersAndBudgetIntegrationTests
{
    [Fact]
    public async Task TasksCrud_CreateListGetUpdateDelete_WorksEndToEnd()
    {
        await using var factory = new WeddingManagerApiFactory();
        using var anonClient = factory.CreateClient();
        var owner = await WeddingManagerApiFactory.RegisterUserAsync(anonClient, "tasks-owner@example.com", "Owner");
        using var client = factory.CreateAuthenticatedClient(owner.Token);
        var weddingId = await WeddingManagerApiFactory.CreateWeddingAsync(client);

        var dueDate = new DateOnly(2027, 4, 10);
        using var createWithDate = await client.PostAsJsonAsync($"/api/weddings/{weddingId}/tasks", new CreateWeddingTaskDto
        {
            Title = "Book photographer",
            Description = "Review portfolios",
            DueDate = dueDate
        });
        Assert.Equal(HttpStatusCode.OK, createWithDate.StatusCode);
        var task1 = await createWithDate.Content.ReadFromJsonAsync<TaskResponseDto>();
        Assert.NotNull(task1);
        Assert.Equal(dueDate, task1!.DueDate);
        Assert.False(task1.IsCompleted);

        using var createNoDate = await client.PostAsJsonAsync($"/api/weddings/{weddingId}/tasks", new CreateWeddingTaskDto
        {
            Title = "Draft seating chart",
            Description = "Waiting on final RSVPs",
            DueDate = null
        });
        Assert.Equal(HttpStatusCode.OK, createNoDate.StatusCode);
        var task2 = await createNoDate.Content.ReadFromJsonAsync<TaskResponseDto>();
        Assert.NotNull(task2);
        Assert.Null(task2!.DueDate);

        var tasks = await client.GetFromJsonAsync<List<TaskResponseDto>>($"/api/weddings/{weddingId}/tasks");
        Assert.NotNull(tasks);
        Assert.Equal(2, tasks!.Count);

        var single = await client.GetFromJsonAsync<TaskResponseDto>($"/api/weddings/{weddingId}/tasks/{task1.Id}");
        Assert.NotNull(single);
        Assert.Equal("Book photographer", single!.Title);

        using var updateResp = await client.PutAsJsonAsync($"/api/weddings/{weddingId}/tasks/{task1.Id}", new UpdateWeddingTaskDto
        {
            Title = "Photographer booked",
            Description = "Signed contract",
            DueDate = dueDate,
            IsCompleted = true
        });
        Assert.Equal(HttpStatusCode.OK, updateResp.StatusCode);

        var updated = await client.GetFromJsonAsync<TaskResponseDto>($"/api/weddings/{weddingId}/tasks/{task1.Id}");
        Assert.NotNull(updated);
        Assert.Equal("Photographer booked", updated!.Title);
        Assert.Equal("Signed contract", updated.Description);
        Assert.True(updated.IsCompleted);

        using var deleteResp = await client.DeleteAsync($"/api/weddings/{weddingId}/tasks/{task1.Id}");
        Assert.Equal(HttpStatusCode.OK, deleteResp.StatusCode);

        using var fetchDeletedResp = await client.GetAsync($"/api/weddings/{weddingId}/tasks/{task1.Id}");
        Assert.Equal(HttpStatusCode.NotFound, fetchDeletedResp.StatusCode);
    }

    [Fact]
    public async Task SuppliersCrudAndArchivedReadOnlyEnforcement_WorksEndToEnd()
    {
        await using var factory = new WeddingManagerApiFactory();
        using var anonClient = factory.CreateClient();
        var owner = await WeddingManagerApiFactory.RegisterUserAsync(anonClient, "suppliers-owner@example.com", "Owner");
        using var client = factory.CreateAuthenticatedClient(owner.Token);
        var weddingId = await WeddingManagerApiFactory.CreateWeddingAsync(client);

        using var createResp = await client.PostAsJsonAsync(
            $"/api/weddings/{weddingId}/suppliers/CreateSupplier",
            new CreateSupplierDto
            {
                Name = "Golden Catering",
                Email = "hello@goldencatering.example",
                PhoneNumber = "555-0100",
                Description = "Full dinner service",
                Status = SupplierStatus.Researching,
                Category = SupplierCategory.Catering
            });
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var created = await createResp.Content.ReadFromJsonAsync<SupplierResponseDto>();
        Assert.NotNull(created);
        var supplierId = created!.Id;

        var activeList = await client.GetFromJsonAsync<List<SupplierResponseDto>>(
            $"/api/weddings/{weddingId}/suppliers/GetAllSuppliers");
        Assert.NotNull(activeList);
        Assert.Contains(activeList!, s => s.Id == supplierId);

        using var updateResp = await client.PutAsJsonAsync(
            $"/api/weddings/{weddingId}/suppliers/{supplierId}",
            new UpdateSupplierDto
            {
                Name = "Golden Catering Co.",
                Email = "bookings@goldencatering.example",
                PhoneNumber = "555-0199",
                Description = "Booked menu tasting",
                Status = SupplierStatus.Booked,
                Category = SupplierCategory.Catering
            });
        Assert.Equal(HttpStatusCode.OK, updateResp.StatusCode);
        var updated = await updateResp.Content.ReadFromJsonAsync<SupplierResponseDto>();
        Assert.NotNull(updated);
        Assert.Equal("Golden Catering Co.", updated!.Name);
        Assert.Equal(SupplierStatus.Booked, updated.Status);

        using var uploadResp = await UploadDocumentAsync(client, weddingId, supplierId, "contract.pdf", "PDF content");
        Assert.Equal(HttpStatusCode.OK, uploadResp.StatusCode);

        using var archiveResp = await client.DeleteAsync($"/api/weddings/{weddingId}/suppliers/{supplierId}");
        Assert.Equal(HttpStatusCode.NoContent, archiveResp.StatusCode);

        var activeAfterArchive = await client.GetFromJsonAsync<List<SupplierResponseDto>>(
            $"/api/weddings/{weddingId}/suppliers/GetAllSuppliers");
        Assert.NotNull(activeAfterArchive);
        Assert.DoesNotContain(activeAfterArchive!, s => s.Id == supplierId);

        var archivedList = await client.GetFromJsonAsync<List<SupplierResponseDto>>(
            $"/api/weddings/{weddingId}/suppliers/GetArchivedSuppliers");
        Assert.NotNull(archivedList);
        var archivedItem = Assert.Single(archivedList!);
        Assert.Equal(supplierId, archivedItem.Id);
        Assert.True(archivedItem.IsArchived);
        Assert.NotNull(archivedItem.ArchivedAt);

        var detailReadOnly = await client.GetFromJsonAsync<SupplierResponseDto>(
            $"/api/weddings/{weddingId}/suppliers/{supplierId}");
        Assert.NotNull(detailReadOnly);
        Assert.True(detailReadOnly!.IsArchived);

        var docsAfterArchive = await client.GetFromJsonAsync<List<SupplierDocumentDto>>(
            $"/api/weddings/{weddingId}/suppliers/{supplierId}/documents/GetSupplierDocuments");
        Assert.NotNull(docsAfterArchive);
        Assert.Single(docsAfterArchive!);

        using var updateArchivedResp = await client.PutAsJsonAsync(
            $"/api/weddings/{weddingId}/suppliers/{supplierId}",
            new UpdateSupplierDto
            {
                Name = "Should Fail",
                Status = SupplierStatus.Quoted,
                Category = SupplierCategory.Catering
            });
        Assert.Equal(HttpStatusCode.NotFound, updateArchivedResp.StatusCode);

        using var uploadArchivedResp = await UploadDocumentAsync(client, weddingId, supplierId, "new.pdf", "Nope");
        Assert.Equal(HttpStatusCode.NotFound, uploadArchivedResp.StatusCode);
    }

    [Fact]
    public async Task BudgetExpensesAndInstallments_CrudAutoSplitAndStatusRecalculation_WorksEndToEnd()
    {
        await using var factory = new WeddingManagerApiFactory();
        using var anonClient = factory.CreateClient();
        var owner = await WeddingManagerApiFactory.RegisterUserAsync(anonClient, "budget-owner@example.com", "Owner");
        using var client = factory.CreateAuthenticatedClient(owner.Token);
        var weddingId = await WeddingManagerApiFactory.CreateWeddingAsync(client);

        using var setBudgetResp = await client.PutAsJsonAsync(
            $"/api/weddings/{weddingId}/budget",
            new UpdatePlannedBudgetDto { PlannedBudget = 20000m });
        Assert.Equal(HttpStatusCode.OK, setBudgetResp.StatusCode);

        using var createSupplierResp = await client.PostAsJsonAsync(
            $"/api/weddings/{weddingId}/suppliers/CreateSupplier",
            new CreateSupplierDto
            {
                Name = "Grand Venue",
                Category = SupplierCategory.Venue,
                Status = SupplierStatus.Booked
            });
        createSupplierResp.EnsureSuccessStatusCode();
        var supplier = await createSupplierResp.Content.ReadFromJsonAsync<SupplierResponseDto>();
        Assert.NotNull(supplier);

        var todayUtc = DateOnly.FromDateTime(DateTime.UtcNow);
        using var createExpenseResp = await client.PostAsJsonAsync(
            $"/api/weddings/{weddingId}/expenses",
            new CreateExpenseDto
            {
                Title = "Venue Rental",
                Category = ExpenseType.Venue,
                TotalAmount = 3000m,
                SupplierId = supplier!.Id,
                AutoSplitCount = 3,
                FirstInstallmentDueDate = todayUtc.AddDays(30)
            });
        Assert.Equal(HttpStatusCode.OK, createExpenseResp.StatusCode);
        var expense = await createExpenseResp.Content.ReadFromJsonAsync<ExpenseDto>();
        Assert.NotNull(expense);
        Assert.Equal(ExpenseStatus.Pending, expense!.Status);
        Assert.Equal(3, expense.Installments.Count);
        Assert.Equal(3000m, expense.Installments.Sum(i => i.Amount));

        var inst1 = expense.Installments[0];
        var inst2 = expense.Installments[1];
        var inst3 = expense.Installments[2];

        using var toggle1Resp = await client.PatchAsJsonAsync(
            $"/api/weddings/{weddingId}/expenses/{expense.Id}/installments/{inst1.Id}/toggle",
            new ToggleInstallmentDto { IsPaid = true });
        Assert.Equal(HttpStatusCode.OK, toggle1Resp.StatusCode);
        var after1 = await toggle1Resp.Content.ReadFromJsonAsync<ExpenseDto>();
        Assert.NotNull(after1);
        Assert.Equal(ExpenseStatus.PartiallyPaid, after1!.Status);
        Assert.Equal(1000m, after1.PaidAmount);

        var summaryAfter1 = await client.GetFromJsonAsync<BudgetSummaryDto>($"/api/weddings/{weddingId}/budget");
        Assert.NotNull(summaryAfter1);
        Assert.Equal(3000m, summaryAfter1!.TotalCommitted);
        Assert.Equal(1000m, summaryAfter1.TotalPaid);
        Assert.Equal(2000m, summaryAfter1.TotalRemainingToPay);
        Assert.Equal(17000m, summaryAfter1.RemainingBudget);
        Assert.Equal(15m, summaryAfter1.PercentageUsed);
        Assert.Equal(2, summaryAfter1.UpcomingInstallments.Count);

        using (var toggle2Resp = await client.PatchAsJsonAsync(
            $"/api/weddings/{weddingId}/expenses/{expense.Id}/installments/{inst2.Id}/toggle",
            new ToggleInstallmentDto { IsPaid = true }))
        {
            toggle2Resp.EnsureSuccessStatusCode();
        }

        using var toggle3PaidResp = await client.PatchAsJsonAsync(
            $"/api/weddings/{weddingId}/expenses/{expense.Id}/installments/{inst3.Id}/toggle",
            new ToggleInstallmentDto { IsPaid = true });
        Assert.Equal(HttpStatusCode.OK, toggle3PaidResp.StatusCode);
        var afterAllPaid = await toggle3PaidResp.Content.ReadFromJsonAsync<ExpenseDto>();
        Assert.NotNull(afterAllPaid);
        Assert.Equal(ExpenseStatus.Paid, afterAllPaid!.Status);
        Assert.Equal(3000m, afterAllPaid.PaidAmount);
        Assert.NotNull(afterAllPaid.PaidDate);

        using var toggle3UnpaidResp = await client.PatchAsJsonAsync(
            $"/api/weddings/{weddingId}/expenses/{expense.Id}/installments/{inst3.Id}/toggle",
            new ToggleInstallmentDto { IsPaid = false });
        Assert.Equal(HttpStatusCode.OK, toggle3UnpaidResp.StatusCode);
        var afterUnpaid = await toggle3UnpaidResp.Content.ReadFromJsonAsync<ExpenseDto>();
        Assert.NotNull(afterUnpaid);
        Assert.Equal(ExpenseStatus.PartiallyPaid, afterUnpaid!.Status);
        Assert.Null(afterUnpaid.PaidDate);

        using var createOverdueResp = await client.PostAsJsonAsync(
            $"/api/weddings/{weddingId}/expenses",
            new CreateExpenseDto
            {
                Title = "Lighting Deposit",
                Category = ExpenseType.Decoration,
                TotalAmount = 500m,
                Installments =
                [
                    new ExpenseInstallmentInputDto
                    {
                        Amount = 500m,
                        DueDate = todayUtc.AddDays(-5),
                        IsPaid = false
                    }
                ]
            });
        Assert.Equal(HttpStatusCode.OK, createOverdueResp.StatusCode);
        var overdueExpense = await createOverdueResp.Content.ReadFromJsonAsync<ExpenseDto>();
        Assert.NotNull(overdueExpense);
        Assert.Equal(ExpenseStatus.Overdue, overdueExpense!.Status);

        var summaryWithOverdue = await client.GetFromJsonAsync<BudgetSummaryDto>($"/api/weddings/{weddingId}/budget");
        Assert.NotNull(summaryWithOverdue);
        Assert.Equal(1, summaryWithOverdue!.OverdueInstallmentCount);

        using var updateExpenseResp = await client.PutAsJsonAsync(
            $"/api/weddings/{weddingId}/expenses/{overdueExpense.Id}",
            new UpdateExpenseDto
            {
                Title = "Lighting Deposit (Updated)",
                Category = ExpenseType.Decoration,
                TotalAmount = 600m,
                Status = ExpenseStatus.Pending,
                DueDate = todayUtc.AddDays(14)
            });
        Assert.Equal(HttpStatusCode.OK, updateExpenseResp.StatusCode);
        var updatedExpense = await updateExpenseResp.Content.ReadFromJsonAsync<ExpenseDto>();
        Assert.NotNull(updatedExpense);
        Assert.Equal("Lighting Deposit (Updated)", updatedExpense!.Title);
        Assert.Equal(600m, updatedExpense.TotalAmount);

        using var deleteExpenseResp = await client.DeleteAsync(
            $"/api/weddings/{weddingId}/expenses/{overdueExpense.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleteExpenseResp.StatusCode);

        var finalSummary = await client.GetFromJsonAsync<BudgetSummaryDto>($"/api/weddings/{weddingId}/budget");
        Assert.NotNull(finalSummary);
        Assert.DoesNotContain(finalSummary!.Expenses, e => e.Id == overdueExpense.Id);
    }

    private static Task<HttpResponseMessage> UploadDocumentAsync(
        HttpClient client,
        Guid weddingId,
        Guid supplierId,
        string fileName,
        string textContent)
    {
        var multipart = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(Encoding.UTF8.GetBytes(textContent));
        fileContent.Headers.ContentType = MediaTypeHeaderValue.Parse("application/pdf");
        multipart.Add(fileContent, "file", fileName);
        multipart.Add(new StringContent(DocumentType.Contract.ToString()), "documentType");

        return client.PostAsync(
            $"/api/weddings/{weddingId}/suppliers/{supplierId}/documents/UploadSupplierDocument",
            multipart);
    }
}
