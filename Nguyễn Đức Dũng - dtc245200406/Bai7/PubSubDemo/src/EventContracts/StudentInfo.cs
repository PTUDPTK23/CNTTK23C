namespace EventContracts;

public static class StudentInfo
{
    public const string Mssv = "dtc245200406";      // MSSV cua sinh vien
    public static string Last4 => Mssv[^4..];      // 0406
    public static string Tag => $"[{Mssv}]";       // [dtc245200406]
}
