namespace EventContracts;

public static class StudentInfo
{
    public const string Mssv = "dtc245200572";

    public static string Last4 => Mssv[^4..];

    public static string Tag => $"[{Mssv}]";
}
