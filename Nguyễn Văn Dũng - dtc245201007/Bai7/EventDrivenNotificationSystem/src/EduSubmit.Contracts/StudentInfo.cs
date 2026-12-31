namespace EduSubmit.Contracts;

public static class StudentInfo
{
    public const string Mssv = "dtc245201007";
    public static string Last4 => Mssv[^4..];
    public static string Tag => $"[{Mssv}]";
}