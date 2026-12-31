// Dung chung cho WebApi va BackendWorker. MSSV phai giong tep .env
public static class StudentInfo
{
    public const string Mssv = "dtcmau000457";
    public static int IdBase => int.Parse(Mssv[^4..]) * 100;
    public static string Tag => $"[{Mssv}]";
}
