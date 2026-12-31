namespace EventContracts;

/// <summary>
/// Thong tin sinh vien dung cho bai tap.
/// LUY Y: CHI CAN SUA DONG MSSV DUOI DAY khi chay tren may cua ban / nop bai
/// de moi dong log cua Publisher va Subscriber co prefix [MSSV] (phuc vu chup man hinh).
/// </summary>
public static class StudentInfo
{
    public const string Mssv = "dtc245120051"; // <-- SUA MSSV CUA BAN TAI DONG NAY

    // 4 ky tu cuoi cua MSSV, dung trong EventId: EVT-0051-xxxxxx
    public static string Last4 => Mssv[^4..];

    // Prefix bat dau moi dong log: [dtc245120051]
    public static string Tag => $"[{Mssv}]";
}
