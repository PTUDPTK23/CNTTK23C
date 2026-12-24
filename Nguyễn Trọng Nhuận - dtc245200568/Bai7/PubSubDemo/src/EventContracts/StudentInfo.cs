namespace EventContracts;

public static class StudentInfo
{
    public const string Mssv = "dtc245200568";
    public static string Last4 => Mssv[^4..];

    // Tiền tố in đầu mỗi dòng log
    public static string Tag => $"[{Mssv}]";
}
