using System.Net;
using System.Text;
using System.Text.Json;

const string baseUrl = "http://localhost:5000";
using var client = new HttpClient();

var home = await client.GetAsync($"{baseUrl}/");
await Expect(home, HttpStatusCode.OK, "GET /");

var valid = await PostJson(
    client,
    $"{baseUrl}/api/submissions",
    """{"assignmentId":1,"studentId":"TEST-SV","answerText":"gRPC dung hop dong .proto de tao client stub va server stub."}""");
await Expect(valid, HttpStatusCode.OK, "Nop bai hop le");
using var validJson = JsonDocument.Parse(await valid.Content.ReadAsStringAsync());
var submissionId = validJson.RootElement.GetProperty("submissionId").GetInt32();
if (validJson.RootElement.GetProperty("score").GetInt32() != 8 ||
    validJson.RootElement.GetProperty("grader").GetString() != "Grading.GrpcService")
{
    throw new InvalidOperationException("Ket qua cham gRPC khong dung.");
}
Console.WriteLine($"PASS: POST hop le, submission {submissionId}, diem 8 do gRPC cham");

var shortAnswer = await PostJson(
    client,
    $"{baseUrl}/api/submissions",
    """{"assignmentId":1,"studentId":"TEST-SV","answerText":"ok"}""");
await Expect(shortAnswer, HttpStatusCode.OK, "Nop cau tra loi ngan");
using var shortJson = JsonDocument.Parse(await shortAnswer.Content.ReadAsStringAsync());
if (shortJson.RootElement.GetProperty("score").GetInt32() != 3)
{
    throw new InvalidOperationException("Cau tra loi ngan phai duoc 3 diem.");
}
Console.WriteLine("PASS: Cau tra loi ngan duoc 3 diem");

var missingAnswer = await PostJson(
    client,
    $"{baseUrl}/api/submissions",
    """{"assignmentId":1,"studentId":"TEST-SV"}""");
await Expect(missingAnswer, HttpStatusCode.BadRequest, "Thieu answerText");

using var malformedRequest = new StringContent(
    "{\"assignmentId\":1,\"studentId\":",
    Encoding.UTF8,
    "application/json");
var malformed = await client.PostAsync(
    $"{baseUrl}/api/submissions",
    malformedRequest);
await Expect(malformed, HttpStatusCode.BadRequest, "JSON hong");

using var historyResponse = await client.GetAsync(
    $"{baseUrl}/api/submissions/history/TEST-SV");
await Expect(historyResponse, HttpStatusCode.OK, "BT1 GetSubmissionHistory");
using var history = JsonDocument.Parse(await historyResponse.Content.ReadAsStringAsync());
if (!history.RootElement.GetProperty("records").EnumerateArray().Any(record =>
        record.GetProperty("submissionId").GetInt32() == submissionId))
{
    throw new InvalidOperationException("BT1 khong tra ve bai nop vua cham.");
}
Console.WriteLine("PASS: BT1 co bai nop vua cham");

var restGrade = await PostJson(
    client,
    $"{baseUrl}/api/grading",
    """{"submissionId":2001,"assignmentId":1,"studentId":"TEST-SV","answerText":"gRPC dung hop dong .proto de tao client stub va server stub."}""");
await Expect(restGrade, HttpStatusCode.OK, "BT3 REST grading");
Console.WriteLine("PASS: REST grading endpoint hoat dong");
Console.WriteLine("Tat Grading.GrpcService va gui lai POST hop le de kiem tra 503.");

static async Task Expect(
    HttpResponseMessage response,
    HttpStatusCode expected,
    string testName)
{
    if (response.StatusCode != expected)
    {
        var body = await response.Content.ReadAsStringAsync();
        throw new InvalidOperationException(
            $"{testName}: mong doi {(int)expected}, nhan {(int)response.StatusCode}. {body}");
    }

    Console.WriteLine($"PASS: {testName} -> {(int)response.StatusCode}");
}

static Task<HttpResponseMessage> PostJson(
    HttpClient client,
    string url,
    string json)
{
    return client.PostAsync(
        url,
        new StringContent(json, Encoding.UTF8, "application/json"));
}
