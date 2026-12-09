using SkillSync.SharedKernel.Messaging;

namespace SkillSync.Catalogue.Application.Video;

internal sealed record HandleVideoWebhookCommand(
    string SignatureHeader,
    string Body) : ICommand;
