// ===== THÔNG TIN CÁ NHÂN – SINH VIÊN =====
public static class StudentInfo
{
    public const string Mssv = "dtc245200390";
    public static int IdBase => int.Parse(Mssv[^4..]) * 100; // 39000
    public static string Tag => $"[{Mssv}]";
}
