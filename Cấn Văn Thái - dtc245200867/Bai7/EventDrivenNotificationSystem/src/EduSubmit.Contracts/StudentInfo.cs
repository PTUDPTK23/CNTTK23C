namespace EduSubmit.Contracts;

public static class StudentInfo
{
    public const string Mssv = "dtc245200867";
    public static int SubmissionIdBase => int.Parse(Mssv[^4..]) * 100; // 0867 -> 86700 -> bài đầu: 86701
    public static string Tag => $"[{Mssv}]";
}
