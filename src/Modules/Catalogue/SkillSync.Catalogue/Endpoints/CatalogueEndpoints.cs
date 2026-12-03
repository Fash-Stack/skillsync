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

        coursesGroup.MapCourseEndpoints(resultFilter);
        coursesGroup.MapSectionEndpoints(resultFilter);
        coursesGroup.MapLessonEndpoints(resultFilter);

        return coursesGroup;
    }
}
