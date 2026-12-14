using SkillSync.Payments.Application.Abstractions;
using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Payments.Application.GetMyInstalments;

internal sealed class GetMyInstalmentsHandler(IInstalmentReadQueries readQueries)
    : IQueryHandler<GetMyInstalmentsQuery, MyInstalmentsResponse>
{
    public async Task<Result<MyInstalmentsResponse>> Handle(
        GetMyInstalmentsQuery query,
        CancellationToken cancellationToken)
    {
        var plans = await readQueries.GetForStudentAsync(
            query.StudentId,
            cancellationToken);

        return Result.Success(new MyInstalmentsResponse(plans));
    }
}
