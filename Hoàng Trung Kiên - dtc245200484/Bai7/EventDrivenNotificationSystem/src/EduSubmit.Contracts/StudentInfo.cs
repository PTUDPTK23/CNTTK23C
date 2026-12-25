namespace EduSubmit.Contracts;

public static class StudentInfo
{
    public const string Mssv = "dtc245200484";

    public static int SubmissionIdBase => int.Parse(Mssv[^4..]) * 100;

    public static string Tag => $"[{Mssv}]";
}
