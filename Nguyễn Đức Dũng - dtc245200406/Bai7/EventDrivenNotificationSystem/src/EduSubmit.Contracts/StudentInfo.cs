namespace EduSubmit.Contracts;

public static class StudentInfo
{
    public const string Mssv = "dtc245200406";
    public static string Last4 => Mssv[^4..];                 // 0406
    public static string Tag => $"[{Mssv}]";                  // [dtc245200406]

    // bai dau tien = 4 so cuoi x 100 + 1  -> 0406 -> 40601, 40602 ...
    public static int SubmissionIdBase => int.Parse(Last4) * 100 + 1;
}
