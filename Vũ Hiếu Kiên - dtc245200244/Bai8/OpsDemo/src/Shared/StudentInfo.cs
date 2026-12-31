// ===== THONG TIN CA NHAN - SINH VIEN BAT BUOC SUA TRUOC KHI CHAY =====
// Ma job bat dau tu <4 so cuoi MSSV> x 100 + 1 (MSSV ...0244 -> 24401, 24402, ...)
public static class StudentInfo
{
    public const string Mssv = "dtc245200244";

    public static int IdBase => int.Parse(Mssv[^4..]) * 100;

    public static string Tag => $"[{Mssv}]";
}
