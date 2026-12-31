namespace Notification.Api.Hubs;

public static class SubmissionGroups
{
    public static string ForSubmission(int id) => $"submission:{id}";
}
