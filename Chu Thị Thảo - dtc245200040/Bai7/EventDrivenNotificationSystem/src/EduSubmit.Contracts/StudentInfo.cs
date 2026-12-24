namespace EduSubmit.Contracts;

public static class StudentInfo
{
    public const string Mssv = "dtc245200040";
    public static int SubmissionIdBase => int.Parse(Mssv[^4..]) * 100; // 4000 -> bài đầu là 4001
    public static string Tag => $"[{Mssv}]";
}