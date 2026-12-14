using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using SkillSync.Api.IntegrationTests.Fixtures;
using SkillSync.Catalogue.Contracts.Events;
using SkillSync.Catalogue.Infrastructure.Persistence;
using SkillSync.Identity.Infrastructure.Identity;
using SkillSync.SharedKernel.Security;

namespace SkillSync.Api.IntegrationTests.Catalogue;

public class CourseFlowTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Password = "Password1!";

    // The auth endpoints are rate limited per IP (5 registrations / 10 logins per
    // minute), so each test class run shares one instructor and one admin client.
    private static HttpClient? _sharedInstructor;
    private static HttpClient? _sharedAdmin;
    private static HttpClient? _sharedOtherInstructor;

    private async Task<HttpClient> GetSharedInstructorAsync()
    {
        if (_sharedInstructor is null)
        {
            _sharedInstructor = await CreateUserClientAsync(Roles.Instructor);
        }

        return _sharedInstructor;
    }

    private async Task<HttpClient> GetSharedAdminAsync()
    {
        if (_sharedAdmin is null)
        {
            _sharedAdmin = await CreateUserClientAsync(Roles.Admin);
        }

        return _sharedAdmin;
    }

    private async Task<HttpClient> GetSharedOtherInstructorAsync()
    {
        if (_sharedOtherInstructor is null)
        {
            _sharedOtherInstructor = await CreateUserClientAsync(Roles.Instructor);
        }

        return _sharedOtherInstructor;
    }

    [Fact]
    public async Task Instructor_can_submit_admin_approves_and_owner_archives_then_restores()
    {
        var instructor = await GetSharedInstructorAsync();
        var admin = await GetSharedAdminAsync();
        var courseId = await CreateSubmitableCourseAsync(instructor);

        var submit = await instructor.PostAsync($"/courses/{courseId}/submit", null);
        Assert.Equal(HttpStatusCode.NoContent, submit.StatusCode);

        var anonymous = factory.CreateClient();

        var hiddenDetail = await anonymous.GetAsync($"/courses/{courseId}");
        Assert.Equal(HttpStatusCode.NotFound, hiddenDetail.StatusCode);

        var hiddenList = await anonymous.GetFromJsonAsync<CourseListResponse>(
            "/courses?page=1&pageSize=20");
        Assert.NotNull(hiddenList);
        Assert.DoesNotContain(hiddenList!.Items, item => item.Id == courseId);

        var reviewList = await admin.GetFromJsonAsync<CourseListResponse>(
            "/courses/review?page=1&pageSize=20");
        Assert.NotNull(reviewList);
        Assert.Contains(reviewList!.Items, item => item.Id == courseId);

        var ownerList = await instructor.GetFromJsonAsync<CourseListResponse>(
            "/courses/mine?page=1&pageSize=20");
        Assert.NotNull(ownerList);
        Assert.Contains(ownerList!.Items, item => item.Id == courseId && item.Status == "InReview");

        var approve = await admin.PostAsync($"/courses/{courseId}/approve", null);
        Assert.Equal(HttpStatusCode.NoContent, approve.StatusCode);

        var publishedList = await anonymous.GetFromJsonAsync<CourseListResponse>(
            "/courses?page=1&pageSize=20");
        Assert.NotNull(publishedList);
        Assert.Contains(publishedList!.Items, item => item.Id == courseId);

        var detail = await anonymous.GetFromJsonAsync<CourseDetail>($"/courses/{courseId}");
        Assert.NotNull(detail);
        Assert.Equal("Published", detail!.Status);

        await AssertOutboxEventCountAsync<CoursePublishedIntegrationEvent>(1);

        await factory.ProcessOutboxAsync();

        await AssertOutboxEventCountAsync<CoursePublishedIntegrationEvent>(1);

        var archive = await instructor.PostAsync($"/courses/{courseId}/archive", null);
        Assert.Equal(HttpStatusCode.NoContent, archive.StatusCode);

        var archivedList = await anonymous.GetFromJsonAsync<CourseListResponse>(
            "/courses?page=1&pageSize=20");
        Assert.NotNull(archivedList);
        Assert.DoesNotContain(archivedList!.Items, item => item.Id == courseId);

        var archivedDetail = await anonymous.GetAsync($"/courses/{courseId}");
        Assert.Equal(HttpStatusCode.NotFound, archivedDetail.StatusCode);

        var ownerArchivedList = await instructor.GetFromJsonAsync<CourseListResponse>(
            "/courses/mine?page=1&pageSize=20");
        Assert.NotNull(ownerArchivedList);
        Assert.Contains(ownerArchivedList!.Items,
            item => item.Id == courseId && item.Status == "Archived");

        var restore = await instructor.PostAsync($"/courses/{courseId}/restore", null);
        Assert.Equal(HttpStatusCode.NoContent, restore.StatusCode);

        var deleteRestored = await instructor.DeleteAsync($"/courses/{courseId}");
        Assert.Equal(HttpStatusCode.Conflict, deleteRestored.StatusCode);

        await AssertOutboxEventCountAsync<CourseArchivedIntegrationEvent>(1);

        await factory.ProcessOutboxAsync();

        await AssertOutboxEventCountAsync<CourseArchivedIntegrationEvent>(1);
    }

    [Fact]
    public async Task Admin_can_return_in_review_course_to_draft_with_reason()
    {
        var instructor = await GetSharedInstructorAsync();
        var admin = await GetSharedAdminAsync();
        var courseId = await CreateSubmitableCourseAsync(instructor);

        var submit = await instructor.PostAsync($"/courses/{courseId}/submit", null);
        Assert.Equal(HttpStatusCode.NoContent, submit.StatusCode);

        var missingReason = await admin.PostAsJsonAsync(
            $"/courses/{courseId}/return",
            new ReturnCourseRequest(" "));
        Assert.Equal(HttpStatusCode.BadRequest, missingReason.StatusCode);

        var @return = await admin.PostAsJsonAsync(
            $"/courses/{courseId}/return",
            new ReturnCourseRequest("The last section needs more lessons"));
        Assert.Equal(HttpStatusCode.NoContent, @return.StatusCode);

        var detail = await instructor.GetFromJsonAsync<CourseDetail>($"/courses/{courseId}");
        Assert.NotNull(detail);
        Assert.Equal("Draft", detail!.Status);
    }

    [Fact]
    public async Task Owner_sees_return_reason_and_it_clears_on_resubmit()
    {
        const string reason = "The last section needs more lessons";

        var instructor = await GetSharedInstructorAsync();
        var admin = await GetSharedAdminAsync();
        var otherInstructor = await GetSharedOtherInstructorAsync();
        var courseId = await CreateSubmitableCourseAsync(instructor);

        var submit = await instructor.PostAsync($"/courses/{courseId}/submit", null);
        Assert.Equal(HttpStatusCode.NoContent, submit.StatusCode);

        var @return = await admin.PostAsJsonAsync(
            $"/courses/{courseId}/return",
            new ReturnCourseRequest(reason));
        Assert.Equal(HttpStatusCode.NoContent, @return.StatusCode);

        var ownerDetail = await instructor.GetFromJsonAsync<CourseDetail>(
            $"/courses/{courseId}");
        Assert.NotNull(ownerDetail);
        Assert.Equal(reason, ownerDetail!.ReturnedReason);

        var ownerList = await instructor.GetFromJsonAsync<CourseListResponse>(
            "/courses/mine?page=1&pageSize=20");
        Assert.NotNull(ownerList);
        var ownerItem = Assert.Single(
            ownerList!.Items,
            item => item.Id == courseId);
        Assert.Equal(reason, ownerItem.ReturnedReason);

        var anonymous = factory.CreateClient();
        var publicDetail = await anonymous.GetAsync($"/courses/{courseId}");
        Assert.Equal(HttpStatusCode.NotFound, publicDetail.StatusCode);

        var otherDetail = await otherInstructor.GetAsync($"/courses/{courseId}");
        Assert.Equal(HttpStatusCode.NotFound, otherDetail.StatusCode);

        var resubmit = await instructor.PostAsync($"/courses/{courseId}/submit", null);
        Assert.Equal(HttpStatusCode.NoContent, resubmit.StatusCode);

        var afterResubmit = await instructor.GetFromJsonAsync<CourseDetail>(
            $"/courses/{courseId}");
        Assert.NotNull(afterResubmit);
        Assert.Null(afterResubmit!.ReturnedReason);

        var approve = await admin.PostAsync($"/courses/{courseId}/approve", null);
        Assert.Equal(HttpStatusCode.NoContent, approve.StatusCode);

        var published = await anonymous.GetFromJsonAsync<CourseDetail>(
            $"/courses/{courseId}");
        Assert.NotNull(published);
        Assert.Equal("Published", published!.Status);
        Assert.Null(published.ReturnedReason);
    }

    [Fact]
    public async Task Another_instructor_cannot_update_or_submit_someone_elses_course()
    {
        var owner = await CreateInstructorClientAsync();
        var otherInstructor = await CreateInstructorClientAsync();

        var create = await owner.PostAsJsonAsync(
            "/courses",
            new CreateCourseRequest("Test Course", 1000, "USD", "Beginner", "English"));
        Assert.Equal(HttpStatusCode.OK, create.StatusCode);

        var created = await create.Content.ReadFromJsonAsync<CreateCourseResponse>();
        Assert.NotNull(created);

        var update = await otherInstructor.PutAsJsonAsync(
            $"/courses/{created!.CourseId}",
            new UpdateCourseDetailsRequest(
                "Hijacked",
                "A short description",
                1000,
                "USD",
                "Beginner",
                "English"));

        Assert.Equal(HttpStatusCode.Forbidden, update.StatusCode);

        var submit = await otherInstructor.PostAsync($"/courses/{created.CourseId}/submit", null);
        Assert.Equal(HttpStatusCode.Forbidden, submit.StatusCode);
    }

    [Fact]
    public async Task Role_gates_block_wrong_roles_on_transition_routes()
    {
        var instructor = await GetSharedInstructorAsync();
        var courseId = await CreateSubmitableCourseAsync(instructor);

        var approveByInstructor = await instructor.PostAsync($"/courses/{courseId}/approve", null);
        Assert.Equal(HttpStatusCode.Forbidden, approveByInstructor.StatusCode);

        var reviewListByInstructor = await instructor.GetAsync("/courses/review");
        Assert.Equal(HttpStatusCode.Forbidden, reviewListByInstructor.StatusCode);

        var admin = await GetSharedAdminAsync();
        var restore = await admin.PostAsync($"/courses/{courseId}/restore", null);
        Assert.Equal(HttpStatusCode.Forbidden, restore.StatusCode);
    }

    [Fact]
    public async Task Draft_course_owner_and_admin_see_video_status_anonymous_gets_404_and_response_is_not_cached()
    {
        var instructor = await GetSharedInstructorAsync();
        var admin = await GetSharedAdminAsync();

        var courseId = await CreateDraftCourseAsync(instructor);

        var update = await instructor.PutAsJsonAsync(
            $"/courses/{courseId}",
            new UpdateCourseDetailsRequest(
                "Test Course",
                "A short description",
                1000,
                "USD",
                "Beginner",
                "English"));
        Assert.Equal(HttpStatusCode.NoContent, update.StatusCode);

        var sectionResponse = await instructor.PostAsJsonAsync(
            $"/courses/{courseId}/sections",
            new AddSectionRequest("Section 1", null));
        Assert.Equal(HttpStatusCode.OK, sectionResponse.StatusCode);
        var section = await sectionResponse.Content.ReadFromJsonAsync<AddSectionResponse>();

        var lessonResponse = await instructor.PostAsJsonAsync(
            $"/courses/{courseId}/sections/{section!.SectionId}/lessons",
            new AddLessonRequest(
                "Lesson 1",
                "Video",
                "https://example.com/lesson",
                10,
                false,
                null));
        Assert.Equal(HttpStatusCode.OK, lessonResponse.StatusCode);
        var lesson = await lessonResponse.Content.ReadFromJsonAsync<AddLessonResponse>();
        Assert.NotNull(lesson);

        var uploadResponse = await instructor.PostAsJsonAsync(
            $"/courses/{courseId}/lessons/{lesson!.LessonId}/video/upload-link",
            new UploadLinkRequest("video/mp4", 1000));
        Assert.Equal(HttpStatusCode.OK, uploadResponse.StatusCode);
        var upload = await uploadResponse.Content.ReadFromJsonAsync<UploadLinkResponse>();
        Assert.NotNull(upload);

        var ownerDetail = await instructor.GetAsync($"/courses/{courseId}");
        Assert.Equal(HttpStatusCode.OK, ownerDetail.StatusCode);
        Assert.Contains("no-store", ownerDetail.Headers.CacheControl?.ToString(), StringComparison.OrdinalIgnoreCase);

        var ownerBody = await ownerDetail.Content.ReadAsStringAsync();
        Assert.Contains("\"videoStatus\":\"Uploading\"", ownerBody, StringComparison.Ordinal);
        Assert.Contains("\"durationSeconds\":null", ownerBody, StringComparison.Ordinal);
        Assert.Contains("\"failureReason\":null", ownerBody, StringComparison.Ordinal);
        Assert.DoesNotContain(upload!.UploadId, ownerBody, StringComparison.Ordinal);
        Assert.DoesNotContain("videoAssetId", ownerBody, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("videoUploadId", ownerBody, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("playback", ownerBody, StringComparison.OrdinalIgnoreCase);

        var adminDetail = await admin.GetAsync($"/courses/{courseId}");
        Assert.Equal(HttpStatusCode.OK, adminDetail.StatusCode);
        var adminBody = await adminDetail.Content.ReadAsStringAsync();
        Assert.Contains("\"videoStatus\":\"Uploading\"", adminBody, StringComparison.Ordinal);

        var anonymous = factory.CreateClient();
        var anonymousDetail = await anonymous.GetAsync($"/courses/{courseId}");
        Assert.Equal(HttpStatusCode.NotFound, anonymousDetail.StatusCode);
    }

    private async Task<HttpClient> CreateUserClientAsync(string role)
    {
        var client = factory.CreateClient();
        var email = $"{role.ToLowerInvariant()}-{Guid.NewGuid():N}@example.com";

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

            var addRole = await userManager.AddToRoleAsync(user!, role);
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

    private Task<HttpClient> CreateInstructorClientAsync() =>
        CreateUserClientAsync(Roles.Instructor);

    private static async Task<Guid> CreateSubmitableCourseAsync(HttpClient client)
    {
        var courseId = await CreateDraftCourseAsync(client);

        var update = await client.PutAsJsonAsync(
            $"/courses/{courseId}",
            new UpdateCourseDetailsRequest(
                "Test Course",
                "A short description",
                1000,
                "USD",
                "Beginner",
                "English"));
        Assert.Equal(HttpStatusCode.NoContent, update.StatusCode);

        var sectionResponse = await client.PostAsJsonAsync(
            $"/courses/{courseId}/sections",
            new AddSectionRequest("Section 1", null));
        Assert.Equal(HttpStatusCode.OK, sectionResponse.StatusCode);

        var section = await sectionResponse.Content
            .ReadFromJsonAsync<AddSectionResponse>();
        Assert.NotNull(section);

        var lessonResponse = await client.PostAsJsonAsync(
            $"/courses/{courseId}/sections/{section!.SectionId}/lessons",
            new AddLessonRequest(
                "Lesson 1",
                "Reading",
                "https://example.com/lesson",
                10,
                false,
                null));
        Assert.Equal(HttpStatusCode.OK, lessonResponse.StatusCode);

        return courseId;
    }

    private static async Task<Guid> CreateDraftCourseAsync(HttpClient client)
    {
        var response = await client.PostAsJsonAsync(
            "/courses",
            new CreateCourseRequest("Test Course", 1000, "USD", "Beginner", "English"));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var created = await response.Content.ReadFromJsonAsync<CreateCourseResponse>();
        Assert.NotNull(created);

        return created!.CourseId;
    }

    private async Task AssertOutboxEventCountAsync<TEvent>(int expected)
    {
        using var scope = factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<CatalogueDbContext>();
        var eventType = typeof(TEvent).FullName!;

        var count = await dbContext.OutboxMessages
            .CountAsync(message => message.Type == eventType);

        Assert.Equal(expected, count);
    }

    private sealed record RegisterRequest(
        string Email,
        string Password,
        string DisplayName);

    private sealed record LoginRequest(string Email, string Password);

    private sealed record TokensResponse(string AccessToken, string RefreshToken);

    private sealed record CreateCourseRequest(
        string Title,
        long Price,
        string Currency,
        string Level,
        string Language);

    private sealed record CreateCourseResponse(Guid CourseId);

    private sealed record UpdateCourseDetailsRequest(
        string Title,
        string? ShortDescription,
        long Price,
        string Currency,
        string Level,
        string Language);

    private sealed record AddSectionRequest(string Title, int? Position);

    private sealed record AddSectionResponse(Guid SectionId);

    private sealed record AddLessonRequest(
        string Title,
        string Type,
        string ContentLink,
        int DurationMinutes,
        bool FreePreview,
        int? Position);

    private sealed record ReturnCourseRequest(string Reason);

    private sealed record AddLessonResponse(Guid LessonId);

    private sealed record UploadLinkRequest(string FileType, long FileSizeBytes);

    private sealed record UploadLinkResponse(string UploadId, string UploadUrl);

    private sealed record CourseListResponse(
        IReadOnlyCollection<CourseListItem> Items,
        int Page,
        int PageSize,
        int TotalCount);

    private sealed record CourseListItem(
        Guid Id,
        string Title,
        string Status,
        string? ReturnedReason);

    private sealed record CourseDetail(
        Guid Id,
        string Title,
        string Status,
        string? ReturnedReason);
}
