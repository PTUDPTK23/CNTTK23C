
using System.Net.Http.Json;
using System.Text.Json;

// Dia chi Submission REST API.
const string apiUrl = "http://localhost:5000/api/submissions";

// Tao HTTP Client.
using var httpClient = new HttpClient();

Console.WriteLine("======================================");
Console.WriteLine("       SUBMISSION GRPC CLIENT");
Console.WriteLine("======================================");

// Nhap thong tin bai nop.
Console.Write("Nhap Assignment ID: ");
string assignmentId = Console.ReadLine() ?? "";

Console.Write("Nhap Student ID: ");
string studentId = Console.ReadLine() ?? "";

Console.Write("Nhap noi dung bai lam: ");
string answerText = Console.ReadLine() ?? "";

// Tao du lieu gui len REST API.
var submission = new
{
    assignmentId,
    studentId,
    answerText
};

try
{
    Console.WriteLine();
    Console.WriteLine("Dang gui bai nop...");

    // Gui POST request den Submission REST API.
    HttpResponseMessage response = await httpClient.PostAsJsonAsync(
        apiUrl,
        submission);

    string responseBody = await response.Content.ReadAsStringAsync();

    Console.WriteLine();
    Console.WriteLine("HTTP Status: " + (int)response.StatusCode);

    if (response.IsSuccessStatusCode)
    {
        // Doc ket qua cham diem tra ve.
        using JsonDocument document = JsonDocument.Parse(responseBody);
        JsonElement result = document.RootElement;

        Console.WriteLine("========== KET QUA CHAM DIEM ==========");
        Console.WriteLine($"Submission ID: {result.GetProperty("submissionId")}");
        Console.WriteLine($"Assignment ID: {result.GetProperty("assignmentId")}");
        Console.WriteLine($"Student ID: {result.GetProperty("studentId")}");
        Console.WriteLine($"Score: {result.GetProperty("score")}");
        Console.WriteLine($"Feedback: {result.GetProperty("feedback")}");
        Console.WriteLine($"Grader: {result.GetProperty("grader")}");
        Console.WriteLine("======================================");
    }
    else
    {
        // Hien thi thong bao neu bai nop khong hop le.
        Console.WriteLine("Gui bai nop that bai.");
        Console.WriteLine(responseBody);
    }
}
catch (HttpRequestException ex)
{
    Console.WriteLine("Khong the ket noi den Submission REST API.");
    Console.WriteLine(ex.Message);
}
catch (JsonException ex)
{
    Console.WriteLine("Khong the doc ket qua JSON.");
    Console.WriteLine(ex.Message);
}
