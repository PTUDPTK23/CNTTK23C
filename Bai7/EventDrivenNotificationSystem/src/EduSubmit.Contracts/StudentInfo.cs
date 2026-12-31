namespace EduSubmit.Contracts;

/// <summary>
/// Thông tin chính chủ: SỬA Mssv thành MSSV của em ở CẢ HAI solution.
/// Mọi log, tên kết nối, mã sự kiện và mã bài nộp đều suy từ đây.
/// </summary>
public static class StudentInfo
{
    public const string Mssv = "dtc245120051"; // <-- SỬA DÒNG NÀY

    /// <summary>4 số cuối MSSV, ví dụ 0051 -> "0051".</summary>
    public static string Last4 => Mssv[^4..];

    /// <summary>Đầu mỗi dòng log để ảnh chụp có dấu hiệu chính chủ.</summary>
    public static string Tag => $"[{Mssv}]";

    /// <summary>Bài nộp đầu tiên = 4 số cuối * 100 + 1: 0051 -> 5101, 5102 ...</summary>
    public static int SubmissionIdBase => int.Parse(Last4) * 100 + 1;
}
