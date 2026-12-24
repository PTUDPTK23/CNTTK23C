// ===== THÔNG TIN CÁ NHÂN SINH VIÊN =====
namespace EventContracts;

public static class StudentInfo
{
    public const string Mssv = "dtc245200598";
    // 4 chữ số cuối MSSV, dùng làm tiền tố mã sự kiện: EVT-0598-a1b2c3
    public static string Last4 => Mssv[^4..];
    // Tiền tố in đầu mỗi dòng Log
    public static string Tag => $"[{Mssv}]";
}