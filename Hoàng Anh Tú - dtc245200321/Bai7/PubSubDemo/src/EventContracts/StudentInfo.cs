// ===== THÔNG TIN CÁ NHÂN – SINH VIÊN BẮT BUỘC SỬA TRƯỚC KHI CHẠY =====
// Họ và tên: Hoàng Anh Tú
namespace EventContracts;

public static class StudentInfo
{
    public const string Mssv = "dtc245200321";

    // 4 chữ số cuối MSSV, dùng làm tiền tố mã sự kiện: EVT-0321-a1b2c3
    public static string Last4 => Mssv[^4..];

    // Tiền tố in đầu mỗi dòng log
    public static string Tag => $"[{Mssv}]";
}
