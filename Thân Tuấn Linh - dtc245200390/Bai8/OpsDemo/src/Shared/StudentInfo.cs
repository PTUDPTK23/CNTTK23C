// ===== THÔNG TIN CÁ NHÂN =====
public static class StudentInfo
{
    public const string Mssv = "dtc245200390";
    public static int IdBase => int.Parse(Mssv[^4..]) * 100;
    public static string Tag => $"[{Mssv}]";
}
