using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

using SkillSync.Api.IntegrationTests.Fixtures;
using SkillSync.Identity.Infrastructure.Identity;
using SkillSync.SharedKernel.Security;

namespace SkillSync.Api.IntegrationTests.Payments;

public class PaymentsEndpointsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Password = "Password1!";

    private static int _ipCounter;

    [Fact]
    public async Task Start_plan_without_token_is_unauthorized()
    {
        var client = factory.CreateClient();

        client.DefaultRequestHeaders.Add("CF-Connecting-IP", NextClientIp());

        var response = await client.PostAsJsonAsync(
            "/payments/plans",
            new StartPlanRequest(Guid.NewGuid(), 2, LagosToday().AddDays(1)));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Non_student_is_forbidden()
    {
        var (_, client) = await CreateStudentClientAsync(withStudentRole: false);

        var response = await client.GetAsync("/payments/my-instalments");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Student_can_start_plan_and_see_it_in_my_instalments()
    {
        var (_, student) = await CreateStudentClientAsync();
        var courseId = await CreateCourseAsync();

        var started = await StartPlanAsync(student, courseId);

        Assert.False(started.ReusedExistingPlan);
        Assert.Equal(2, started.Parts);
        Assert.StartsWith("https://pay.example.test/", started.PaymentLinkUrl, StringComparison.Ordinal);
        Assert.Equal(500.00m, started.FirstInstalmentAmount.Amount);
        Assert.Equal("NGN", started.FirstInstalmentAmount.Currency);

        var mine = await student.GetFromJsonAsync<MyInstalmentsResponse>("/payments/my-instalments");

        Assert.NotNull(mine);
        var plan = Assert.Single(mine!.Plans);
        Assert.Equal(started.PlanId, plan.PlanId);
        Assert.Equal(courseId, plan.CourseId);
        Assert.Equal(1000.00m, plan.TotalAmount);
        Assert.Equal("NGN", plan.Currency);
        Assert.Equal("Active", plan.Status);
        Assert.Equal(2, plan.Instalments.Count);
    }

    [Fact]
    public async Task My_instalments_only_returns_the_current_students_plans()
    {
        var (_, firstStudent) = await CreateStudentClientAsync();
        var (_, secondStudent) = await CreateStudentClientAsync();
        var firstCourse = await CreateCourseAsync();
        var secondCourse = await CreateCourseAsync();

        var firstPlan = await StartPlanAsync(firstStudent, firstCourse);
        var secondPlan = await StartPlanAsync(secondStudent, secondCourse);

        var firstMine = await firstStudent.GetFromJsonAsync<MyInstalmentsResponse>("/payments/my-instalments");
        var secondMine = await secondStudent.GetFromJsonAsync<MyInstalmentsResponse>("/payments/my-instalments");

        Assert.NotNull(firstMine);
        Assert.NotNull(secondMine);
        Assert.Equal(firstPlan.PlanId, Assert.Single(firstMine!.Plans).PlanId);
        Assert.Equal(secondPlan.PlanId, Assert.Single(secondMine!.Plans).PlanId);
    }

    [Fact]
    public async Task Owner_can_pay_the_next_unpaid_instalment()
    {
        var (_, student) = await CreateStudentClientAsync();
        var courseId = await CreateCourseAsync();
        var started = await StartPlanAsync(student, courseId);

        var response = await student.PostAsync(
            $"/payments/plans/{started.PlanId}/instalments/1/pay",
            null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var paid = await response.Content.ReadFromJsonAsync<PayInstalmentResponseDto>();
        Assert.NotNull(paid);
        Assert.Equal(started.PlanId, paid!.PlanId);
        Assert.Equal(1, paid.InstalmentNumber);
        Assert.Equal(500.00m, paid.Amount.Amount);
        Assert.StartsWith("https://pay.example.test/", paid.PaymentLinkUrl, StringComparison.Ordinal);
        Assert.NotEqual(started.Reference, paid.Reference);
    }

    [Fact]
    public async Task Other_students_plan_is_not_found()
    {
        var (_, owner) = await CreateStudentClientAsync();
        var (_, other) = await CreateStudentClientAsync();
        var courseId = await CreateCourseAsync();
        var started = await StartPlanAsync(owner, courseId);

        var response = await other.PostAsync(
            $"/payments/plans/{started.PlanId}/instalments/1/pay",
            null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Skipping_an_unpaid_instalment_is_a_conflict()
    {
        var (_, student) = await CreateStudentClientAsync();
        var courseId = await CreateCourseAsync();
        var started = await StartPlanAsync(student, courseId);

        var response = await student.PostAsync(
            $"/payments/plans/{started.PlanId}/instalments/2/pay",
            null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Start_plan_endpoint_is_rate_limited()
    {
        var (_, student) = await CreateStudentClientAsync();
        var courseId = await CreateCourseAsync();

        for (var attempt = 0; attempt < 5; attempt++)
        {
            var response = await student.PostAsJsonAsync(
                "/payments/plans",
                new StartPlanRequest(courseId, 2, LagosToday().AddDays(1)));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        var rejected = await student.PostAsJsonAsync(
            "/payments/plans",
            new StartPlanRequest(courseId, 2, LagosToday().AddDays(1)));

        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
    }

    private static string NextClientIp()
    {
        var n = Interlocked.Increment(ref _ipCounter);

        return $"10.0.{n / 256}.{n % 256}";
    }

    private static DateOnly LagosToday() =>
        DateOnly.FromDateTime(
            DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(1)).DateTime);

    private async Task<(Guid UserId, HttpClient Client)> CreateStudentClientAsync(
        bool withStudentRole = true)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("CF-Connecting-IP", NextClientIp());

        var email = $"student-{Guid.NewGuid():N}@example.com";

        var register = await client.PostAsJsonAsync(
            "/auth/register",
            new RegisterRequest(email, Password, "Test Student"));
        Assert.Equal(HttpStatusCode.OK, register.StatusCode);

        var registered = await register.Content.ReadFromJsonAsync<RegisterResponse>();
        Assert.NotNull(registered);

        if (!withStudentRole)
        {
            using var scope = factory.Services.CreateScope();
            var userManager = scope.ServiceProvider
                .GetRequiredService<UserManager<ApplicationUser>>();

            var user = await userManager.FindByEmailAsync(email);
            Assert.NotNull(user);

            var remove = await userManager.RemoveFromRoleAsync(user!, Roles.Student);
            Assert.True(remove.Succeeded);
        }

        await factory.ConfirmUserAsync(email);

        var login = await client.PostAsJsonAsync(
            "/auth/login",
            new LoginRequest(email, Password));
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        var tokens = await login.Content.ReadFromJsonAsync<TokensResponse>();
        Assert.NotNull(tokens);

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", tokens!.AccessToken);

        return (registered!.UserId, client);
    }

    private async Task<HttpClient> CreateInstructorClientAsync()
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("CF-Connecting-IP", NextClientIp());

        var email = $"instructor-{Guid.NewGuid():N}@example.com";

        var register = await client.PostAsJsonAsync(
            "/auth/register",
            new RegisterRequest(email, Password, "Test Instructor"));
        Assert.Equal(HttpStatusCode.OK, register.StatusCode);

        using (var scope = factory.Services.CreateScope())
        {
            var userManager = scope.ServiceProvider
                .GetRequiredService<UserManager<ApplicationUser>>();

            var user = await userManager.FindByEmailAsync(email);
            Assert.NotNull(user);

            var addRole = await userManager.AddToRoleAsync(user!, Roles.Instructor);
            Assert.True(addRole.Succeeded);
        }

        await factory.ConfirmUserAsync(email);

        var login = await client.PostAsJsonAsync(
            "/auth/login",
            new LoginRequest(email, Password));
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        var tokens = await login.Content.ReadFromJsonAsync<TokensResponse>();
        Assert.NotNull(tokens);

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", tokens!.AccessToken);

        return client;
    }

    private async Task<Guid> CreateCourseAsync()
    {
        var instructor = await CreateInstructorClientAsync();

        var response = await instructor.PostAsJsonAsync(
            "/courses",
            new CreateCourseRequest("Payments Course", 1000, "NGN", "Beginner", "English"));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var created = await response.Content.ReadFromJsonAsync<CreateCourseResponse>();
        Assert.NotNull(created);

        return created!.CourseId;
    }

    private static async Task<StartPlanResponse> StartPlanAsync(
        HttpClient student,
        Guid courseId)
    {
        var response = await student.PostAsJsonAsync(
            "/payments/plans",
            new StartPlanRequest(courseId, 2, LagosToday().AddDays(1)));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var started = await response.Content.ReadFromJsonAsync<StartPlanResponse>();
        Assert.NotNull(started);

        return started!;
    }

    private sealed record RegisterRequest(
        string Email,
        string Password,
        string DisplayName);

    private sealed record RegisterResponse(Guid UserId);

    private sealed record LoginRequest(string Email, string Password);

    private sealed record TokensResponse(string AccessToken, string RefreshToken);

    private sealed record CreateCourseRequest(
        string Title,
        long Price,
        string Currency,
        string Level,
        string Language);

    private sealed record CreateCourseResponse(Guid CourseId);

    private sealed record StartPlanRequest(
        Guid CourseId,
        int Parts,
        DateOnly FirstDueDate);

    private sealed record MoneyResponseDto(decimal Amount, string Currency);

    private sealed record StartPlanResponse(
        Guid PlanId,
        string PaymentLinkUrl,
        string Reference,
        bool ReusedExistingPlan,
        int Parts,
        MoneyResponseDto FirstInstalmentAmount);

    private sealed record PayInstalmentResponseDto(
        Guid PlanId,
        int InstalmentNumber,
        MoneyResponseDto Amount,
        string PaymentLinkUrl,
        string Reference);

    private sealed record MyInstalmentsResponse(
        IReadOnlyList<PlanSummaryDto> Plans);

    private sealed record PlanSummaryDto(
        Guid PlanId,
        Guid CourseId,
        decimal TotalAmount,
        string Currency,
        string Status,
        IReadOnlyList<InstalmentSummaryDto> Instalments);

    private sealed record InstalmentSummaryDto(
        int Number,
        decimal Amount,
        string Currency,
        DateOnly DueDate,
        string Status,
        DateTimeOffset? PaidOn);
}
