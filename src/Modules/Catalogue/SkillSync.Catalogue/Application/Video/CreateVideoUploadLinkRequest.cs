namespace SkillSync.Catalogue.Application.Video;

internal sealed record CreateVideoUploadLinkRequest(
    string FileType,
    long FileSizeBytes);
