// ===== THONG TIN CA NHAN - SINH VIEN BAT BUOC SUA TRUOC KHI CHAY =====
// Ma bai nop bat dau tu <4 so cuoi MSSV> x 100 + 1 (MSSV ...0428 -> 42801, 42802, ...)
namespace EduSubmit.Contracts;

public static class StudentInfo
{
    public const string Mssv = "dtc245200428";

    public static int SubmissionIdBase => int.Parse(Mssv[^4..]) * 100;

    public static string Tag => $"[{Mssv}]";
}
