// ===== THONG TIN CA NHAN =====
namespace EventContracts;

public static class StudentInfo
{
    public const string Mssv = "dtc245200171";
    // 4 chu so cuoi MSSV -> tien to ma su kien: EVT-0171-xxxxxx
    public static string Last4 => Mssv[^4..];
    public static string Tag => $"[{Mssv}]";
}
