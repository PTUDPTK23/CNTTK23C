// ===== THONG TIN CA NHAN =====
// Ma bai nop bat dau tu 0171 * 100 + 1 -> 17101, 17102, ...
namespace EduSubmit.Contracts;

public static class StudentInfo
{
    public const string Mssv = "dtc245200171";
    public static int SubmissionIdBase => int.Parse(Mssv[^4..]) * 100;
    public static string Tag => $"[{Mssv}]";
}
