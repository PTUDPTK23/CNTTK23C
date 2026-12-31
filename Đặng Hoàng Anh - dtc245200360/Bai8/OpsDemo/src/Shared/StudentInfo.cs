// Sửa MSSV thành của em (chữ thường), và sửa cả tệp .env cho khớp.
public static class StudentInfo
{
    public const string Mssv = "dtc245200360";
    public static int IdBase => int.Parse(Mssv[^4..]) * 100;
    public static string Tag => $"[{Mssv}]";
}
