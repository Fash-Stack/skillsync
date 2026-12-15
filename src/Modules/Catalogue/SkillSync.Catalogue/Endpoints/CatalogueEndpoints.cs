using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace SkillSync.Catalogue.Endpoints;

internal static class CatalogueEndpoints
{
    internal static RouteGroupBuilder MapCatalogueEndpointsInternal(
        this IEndpointRouteBuilder endpoints,
        IEndpointFilter resultFilter)
    {
        var coursesGroup = endpoints.MapGroup("/courses")
            .WithTags("Catalogue");

        coursesGroup.MapListPublishedCoursesEndpoint(resultFilter);
        coursesGroup.MapGetPublishedCourseEndpoint(resultFilter);
        coursesGroup.MapListMyCoursesEndpoint(resultFilter);
        coursesGroup.MapListCoursesInReviewEndpoint(resultFilter);

        coursesGroup.MapCreateCourseEndpoint(resultFilter);
        coursesGroup.MapUpdateCourseDetailsEndpoint(resultFilter);
        coursesGroup.MapDeleteCourseEndpoint(resultFilter);
        coursesGroup.MapSubmitCourseEndpoint(resultFilter);
        coursesGroup.MapApproveCourseEndpoint(resultFilter);
        coursesGroup.MapReturnCourseEndpoint(resultFilter);
        coursesGroup.MapArchiveCourseEndpoint(resultFilter);
        coursesGroup.MapRestoreCourseEndpoint(resultFilter);

        coursesGroup.MapAddSectionEndpoint(resultFilter);
        coursesGroup.MapRemoveSectionEndpoint(resultFilter);
        coursesGroup.MapMoveSectionEndpoint(resultFilter);

        coursesGroup.MapAddLessonEndpoint(resultFilter);
        coursesGroup.MapRemoveLessonEndpoint(resultFilter);
        coursesGroup.MapMoveLessonEndpoint(resultFilter);

        coursesGroup.MapCreateVideoUploadLinkEndpoint(resultFilter);
        coursesGroup.MapGetFreePreviewPlayLinkEndpoint(resultFilter);

        endpoints.MapVideoWebhookEndpoint(resultFilter);

        return coursesGroup;
    }
}
