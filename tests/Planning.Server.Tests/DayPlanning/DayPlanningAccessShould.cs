using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Planning.Domain.PlannedActivities;
using Planning.Persistence;
using Planning.Shared.Identity.Accounts;

namespace Planning.Server.Tests.DayPlanning;

public class DayPlanningAccessShould(DayPlanningAccessApp app)
    : IClassFixture<DayPlanningAccessApp>
{
    [Fact]
    public async Task KeepAnotherUsersActivityAndProgressPrivateAcrossCookieSessions()
    {
        var date = new DateOnly(2026, 11, 14);
        using var userA = app.CreateClient();
        using var userB = app.CreateClient();
        var emailA = $"user-a-{Guid.NewGuid():N}@example.test";
        var emailB = $"user-b-{Guid.NewGuid():N}@example.test";

        await RegisterAndLoginAsync(userA, emailA);
        await RegisterAndLoginAsync(userB, emailB);

        int activityId;
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();
            var accountA = await dbContext.Users.SingleAsync(user => user.Email == emailA);
            var blockA = await dbContext.TimeBlocks
                .Where(block => block.UserId == accountA.Id)
                .OrderBy(block => block.SortOrder)
                .FirstAsync();
            var activity = new PlannedActivity
            {
                UserId = accountA.Id,
                Name = "Private activity",
                Date = date,
                TimeBlockId = blockA.Id
            };
            dbContext.PlannedActivities.Add(activity);
            await dbContext.SaveChangesAsync();
            activityId = activity.Id;
        }

        using var ownerResponse = await userA.GetAsync(
            $"/api/day-planning/activities/{activityId}");
        ownerResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        using (var ownerBody = JsonDocument.Parse(
                   await ownerResponse.Content.ReadAsStringAsync()))
        {
            ownerBody.RootElement.GetProperty("id").GetInt32().ShouldBe(activityId);
            ownerBody.RootElement.GetProperty("isCompleted").GetBoolean()
                .ShouldBeFalse();
        }

        using var otherDetails = await userB.GetAsync(
            $"/api/day-planning/activities/{activityId}");
        otherDetails.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        using var otherCompletion = await userB.PutAsJsonAsync(
            $"/api/day-planning/activities/{activityId}/completion",
            new { isCompleted = true });
        otherCompletion.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        using var otherDay = await userB.GetAsync(
            $"/api/day-planning/{date:yyyy-MM-dd}");
        otherDay.StatusCode.ShouldBe(HttpStatusCode.OK);
        using (var dayBody = JsonDocument.Parse(
                   await otherDay.Content.ReadAsStringAsync()))
        {
            var activities = dayBody.RootElement.GetProperty("timeBlocks")
                .EnumerateArray()
                .SelectMany(block => block.GetProperty("activities").EnumerateArray());
            activities.Any(activity =>
                activity.GetProperty("id").GetInt32() == activityId)
                .ShouldBeFalse();
        }

        using var ownerAfter = await userA.GetAsync(
            $"/api/day-planning/activities/{activityId}");
        ownerAfter.StatusCode.ShouldBe(HttpStatusCode.OK);
        using (var ownerBody = JsonDocument.Parse(
                   await ownerAfter.Content.ReadAsStringAsync()))
        {
            ownerBody.RootElement.GetProperty("isCompleted").GetBoolean()
                .ShouldBeFalse();
        }

        await using var verifyScope = app.Services.CreateAsyncScope();
        var verifyContext = verifyScope.ServiceProvider
            .GetRequiredService<ApplicationDbContext>();
        (await verifyContext.PlannedActivities.AsNoTracking()
            .SingleAsync(activity => activity.Id == activityId))
            .IsCompleted.ShouldBeFalse();
    }

    private static async Task RegisterAndLoginAsync(HttpClient client, string email)
    {
        const string password = "Password123!";
        using var registration = await client.PostAsJsonAsync(
            "/api/identity/accounts/register",
            new AccountRequest.Register
            {
                Email = email,
                Password = password,
                ConfirmPassword = password
            });
        registration.StatusCode.ShouldBe(HttpStatusCode.Created);

        using var login = await client.PostAsJsonAsync(
            "/api/identity/accounts/login",
            new AccountRequest.Login { Email = email, Password = password });
        login.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        login.Headers.TryGetValues("Set-Cookie", out var cookies)
            .ShouldBeTrue();
        cookies!.ShouldContain(cookie => cookie.StartsWith(
            ".AspNetCore.Identity.Application=", StringComparison.Ordinal));
    }
}
