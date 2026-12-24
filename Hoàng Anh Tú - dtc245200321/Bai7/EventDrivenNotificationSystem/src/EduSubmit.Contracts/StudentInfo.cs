namespace EduSubmit.Contracts;

public static class StudentInfo
{
    public const string Mssv = "dtc245200321";
    public static string Last4 => Mssv[^4..];
    public static string Tag => $"[{Mssv}]";
}