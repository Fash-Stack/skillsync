using SkillSync.Catalogue.Application.Abstractions;
using SkillSync.Catalogue.Domain;

using SkillSync.SharedKernel.Messaging;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Catalogue.Application.Video;

internal sealed class HandleVideoWebhookHandler(
    ICourseRepository courseRepository,
    IVideoWebhookProcessor webhookProcessor)
    : ICommandHandler<HandleVideoWebhookCommand>
{
    public async Task<Result> Handle(HandleVideoWebhookCommand command, CancellationToken cancellationToken)
    {
        var outcome = await webhookProcessor.ProcessAsync(
            command.SignatureHeader,
            command.Body,
            cancellationToken);

        if (outcome.IsFailure)
            return Result.Failure(outcome.Error);

        var @event = outcome.Value;

        if (@event.Action == VideoWebhookAction.None)
            return Result.Success();

        var course = await courseRepository.GetByVideoAssetIdAsync(@event.AssetId, cancellationToken);

        if (course is null)
            return Result.Success();

        // Ignore redelivered events: the state move has already been applied.
        var currentStatus = course.FindLessonByVideoAsset(@event.AssetId)?.VideoStatus;

        if (@event.Action == VideoWebhookAction.Ready && currentStatus == VideoStatus.Ready)
            return Result.Success();

        if (@event.Action == VideoWebhookAction.Failed && currentStatus == VideoStatus.Failed)
            return Result.Success();

        var result = @event.Action == VideoWebhookAction.Ready
            ? MarkVideoReady(course, @event)
            : course.MarkVideoFailed(@event.AssetId);

        if (result.IsFailure)
            return result;

        return await courseRepository.SaveChangesAsync(course, cancellationToken);
    }

    private static Result MarkVideoReady(Course course, VideoWebhookEvent @event)
    {
        // The provider may report the asset ready straight from Uploading.
        course.MarkVideoProcessing(@event.AssetId);

        return course.MarkVideoReady(@event.AssetId, @event.LengthSeconds, @event.SizeBytes);
    }
}
