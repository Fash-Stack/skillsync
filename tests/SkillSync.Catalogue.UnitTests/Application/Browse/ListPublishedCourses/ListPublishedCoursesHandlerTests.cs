using NSubstitute;

using SkillSync.Catalogue.Application.Abstractions;
using SkillSync.Catalogue.Application.Browse.ListPublishedCourses;

using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.UnitTests.Application.Browse.ListPublishedCourses;

public class ListPublishedCoursesHandlerTests
{
    private readonly ICourseReadRepository _readRepository =
        Substitute.For<ICourseReadRepository>();

    [Fact]
    public async Task Handle_ClampsPageAndPageSizeBeforeQuerying()
    {
        _readRepository
            .ListPublishedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>())
            .Returns(new PagedResult<CourseListItemResponse>([], 1, 100, 0));

        var result = await CreateHandler().Handle(
            new ListPublishedCoursesQuery(0, 1000),
            CancellationToken.None);

        Assert.True(result.IsSuccess);

        await _readRepository.Received(1).ListPublishedAsync(
            1,
            100,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ClampsNonPositivePageSizeToAtLeastOne()
    {
        _readRepository
            .ListPublishedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>())
            .Returns(new PagedResult<CourseListItemResponse>([], 1, 1, 0));

        await CreateHandler().Handle(
            new ListPublishedCoursesQuery(1, 0),
            CancellationToken.None);

        await _readRepository.Received(1).ListPublishedAsync(
            1,
            1,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ReturnsRepositoryResult()
    {
        var expected = new PagedResult<CourseListItemResponse>([], 2, 10, 0);

        _readRepository
            .ListPublishedAsync(2, 10, Arg.Any<CancellationToken>())
            .Returns(expected);

        var result = await CreateHandler().Handle(
            new ListPublishedCoursesQuery(2, 10),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Same(expected, result.Value);
    }

    private ListPublishedCoursesHandler CreateHandler() => new(_readRepository);
}
