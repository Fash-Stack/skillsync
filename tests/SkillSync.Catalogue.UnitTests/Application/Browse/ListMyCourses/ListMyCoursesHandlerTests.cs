using NSubstitute;

using SkillSync.Catalogue.Application.Abstractions;
using SkillSync.Catalogue.Application.Browse.ListMyCourses;
using SkillSync.Catalogue.Application.Browse.ListPublishedCourses;

using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.UnitTests.Application.Browse.ListMyCourses;

public class ListMyCoursesHandlerTests
{
    private readonly ICourseReadRepository _readRepository = Substitute.For<ICourseReadRepository>();

    [Fact]
    public async Task Handle_ClampsPageAndPageSize_AndPassesOwnerId()
    {
        _readRepository
            .ListByOwnerAsync(Arg.Any<Guid>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(new PagedResult<CourseListItemResponse>([], 1, 20, 0));

        var ownerId = Guid.NewGuid();

        await CreateHandler().Handle(
            new ListMyCoursesQuery(0, 1000, ownerId),
            CancellationToken.None);

        await _readRepository.Received(1).ListByOwnerAsync(
            ownerId,
            1,
            100,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenValid_ReturnsPagedResult()
    {
        var paged = new PagedResult<CourseListItemResponse>([], 2, 10, 0);

        _readRepository
            .ListByOwnerAsync(Arg.Any<Guid>(), 2, 10, Arg.Any<CancellationToken>())
            .Returns(paged);

        var result = await CreateHandler().Handle(
            new ListMyCoursesQuery(2, 10, Guid.NewGuid()),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Same(paged, result.Value);
    }

    private ListMyCoursesHandler CreateHandler() => new(_readRepository);
}
