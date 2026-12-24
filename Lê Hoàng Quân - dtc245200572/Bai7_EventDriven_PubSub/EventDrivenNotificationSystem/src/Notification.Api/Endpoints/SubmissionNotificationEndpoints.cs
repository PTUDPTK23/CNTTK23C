using EventDrivenNotificationSystem.Contracts;
using Microsoft.AspNetCore.Http.HttpResults;
using Notification.Api.Services;

namespace Notification.Api.Endpoints;

public sealed record SubmissionNotificationsResponse(
    string Mssv,
    int SubmissionId,
    IReadOnlyList<SubmissionNotification> Notifications);

public static class SubmissionNotificationEndpoints
{
    public static void MapSubmissionNotificationEndpoints(this WebApplication app)
    {
        app.MapGet("/api/submissions/{submissionId:int}/notifications",
                Results<Ok<SubmissionNotificationsResponse>, NotFound> (
                    int submissionId,
                    NotificationStore store) =>
                {
                    if (!store.TryGet(submissionId, out var notification) || notification is null)
                        return TypedResults.NotFound();

                    return TypedResults.Ok(new SubmissionNotificationsResponse(
                        StudentInfo.Mssv,
                        submissionId,
                        [notification]));
                })
            .WithName("GetSubmissionNotifications")
            .WithSummary("Get grading notifications for a submission")
            .WithDescription("Returns the graded result stored by Notification.Api.")
            .Produces<SubmissionNotificationsResponse>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status404NotFound);
    }
}
