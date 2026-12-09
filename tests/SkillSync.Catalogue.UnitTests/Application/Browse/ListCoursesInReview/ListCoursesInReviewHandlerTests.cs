using NSubstitute;

using SkillSync.Catalogue.Application.Abstractions;
using SkillSync.Catalogue.Application.Browse.ListCoursesInReview;
using SkillSync.Catalogue.Application.Browse.ListPublishedCourses;

using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.UnitTests.Application.Browse.ListCoursesInReview;

public class ListCoursesInReviewHandlerTests
{
    private readonly ICourseReadRepository _readRepository = Substitute.For<ICourseReadRepository>();

    [Fact]
    public async Task Handle_ClampsPageAndPageSize()
    {
        _readRepository
            .ListInReviewAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(new PagedResult<CourseListItemResponse>([], 1, 20, 0));

        await CreateHandler().Handle(
            new ListCoursesInReviewQuery(-5, 0),
            CancellationToken.None);

        await _readRepository.Received(1).ListInReviewAsync(
            1,
            1,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenValid_ReturnsPagedResult()
    {
        var paged = new PagedResult<CourseListItemResponse>([], 1, 20, 0);

        _readRepository
            .ListInReviewAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(paged);

        var result = await CreateHandler().Handle(
            new ListCoursesInReviewQuery(1, 20),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Same(paged, result.Value);
    }

    private ListCoursesInReviewHandler CreateHandler() => new(_readRepository);
}
