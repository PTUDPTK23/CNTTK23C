// ===== THÔNG TIN CÁ NHÂN – Ma Thị Thanh Tú (dtc245200587) =====
// MSSV dạng chữ thường, khớp với tệp .env (cùng thư mục với compose.yaml).
// Từ MSSV, chương trình sinh ra:
//   - mã job bắt đầu từ <4 số cuối MSSV> x 100 + 1   (MSSV ...0587 -> 58701, 58702, ...)
//   - tiền tố [MSSV] ở đầu mỗi dòng log
//   - trường "student" trong mọi phản hồi JSON
// Tệp này được dùng chung cho WebApi và BackendWorker (xem <Compile Include=...> trong .csproj).
public static class StudentInfo
{
    public const string Mssv = "dtc245200587";

    public static int IdBase => int.Parse(Mssv[^4..]) * 100;

    public static string Tag => $"[{Mssv}]";
}
