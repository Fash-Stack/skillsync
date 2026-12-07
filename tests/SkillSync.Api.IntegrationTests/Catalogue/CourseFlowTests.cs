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

    [Fact]
    public async Task Instructor_can_publish_browse_and_unpublish_course()
    {
        var instructor = await CreateInstructorClientAsync();
        var courseId = await CreatePublishableCourseAsync(instructor);

        var publish = await instructor.PostAsync($"/courses/{courseId}/publish", null);
        Assert.Equal(HttpStatusCode.NoContent, publish.StatusCode);

        var deletePublished = await instructor.DeleteAsync($"/courses/{courseId}");
        Assert.Equal(HttpStatusCode.Conflict, deletePublished.StatusCode);

        using (var scope = factory.Services.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<CatalogueDbContext>();
            var eventType = typeof(CoursePublishedIntegrationEvent).FullName!;

            Assert.True(await dbContext.OutboxMessages
                .AnyAsync(message => message.Type == eventType));
        }

        var anonymous = factory.CreateClient();

        var publishedList = await anonymous.GetFromJsonAsync<CourseListResponse>(
            "/courses?page=1&pageSize=20");
        Assert.NotNull(publishedList);
        Assert.Contains(publishedList!.Items, item => item.Id == courseId);

        var detail = await anonymous.GetFromJsonAsync<CourseDetail>(
            $"/courses/{courseId}");
        Assert.NotNull(detail);
        Assert.Equal("Published", detail!.Status);

        var unpublish = await instructor.PostAsync($"/courses/{courseId}/unpublish", null);
        Assert.Equal(HttpStatusCode.NoContent, unpublish.StatusCode);

        var unpublishedList = await anonymous.GetFromJsonAsync<CourseListResponse>(
            "/courses?page=1&pageSize=20");
        Assert.NotNull(unpublishedList);
        Assert.DoesNotContain(unpublishedList!.Items, item => item.Id == courseId);

        var hiddenDetail = await anonymous.GetAsync($"/courses/{courseId}");
        Assert.Equal(HttpStatusCode.NotFound, hiddenDetail.StatusCode);

        var deleteUnpublished = await instructor.DeleteAsync($"/courses/{courseId}");
        Assert.Equal(HttpStatusCode.Conflict, deleteUnpublished.StatusCode);
    }

    [Fact]
    public async Task Another_instructor_cannot_update_someone_elses_course()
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

        Assert.Equal(HttpStatusCode.Unauthorized, update.StatusCode);
    }

    private async Task<HttpClient> CreateInstructorClientAsync()
    {
        var client = factory.CreateClient();
        var email = $"instructor-{Guid.NewGuid():N}@example.com";

        var register = await client.PostAsJsonAsync(
            "/auth/register",
            new RegisterRequest(email, Password));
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

    private static async Task<Guid> CreatePublishableCourseAsync(HttpClient client)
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
                "Video",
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

    private sealed record RegisterRequest(string Email, string Password);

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

    private sealed record CourseListResponse(
        IReadOnlyCollection<CourseListItem> Items,
        int Page,
        int PageSize,
        int TotalCount);

    private sealed record CourseListItem(Guid Id, string Title);

    private sealed record CourseDetail(Guid Id, string Title, string Status);
}
