param(
    [string]$BaseUrl = "http://127.0.0.1:5096",
    [int]$Count = 10
)

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Net.Http
$client = [System.Net.Http.HttpClient]::new()
$results = [System.Collections.Generic.List[object]]::new()

try {
    for ($i = 1; $i -le $Count; $i++) {
        $requestBody = @{
            studentId = "BT2-SV-{0:D2}" -f $i
            assignmentId = "BT2-ASSIGNMENT"
            answerText = "Bai nop thu $i dung de kiem thu worker va co do dai du de grading."
            priority = 1
        } | ConvertTo-Json -Compress

        $content = [System.Net.Http.StringContent]::new(
            $requestBody,
            [System.Text.Encoding]::UTF8,
            "application/json")
        $response = $client.PostAsync("$BaseUrl/api/submissions", $content).GetAwaiter().GetResult()
        $responseBody = $response.Content.ReadAsStringAsync().GetAwaiter().GetResult()

        if ([int]$response.StatusCode -ne 202) {
            throw "Submission $i failed with HTTP $([int]$response.StatusCode): $responseBody"
        }

        $accepted = $responseBody | ConvertFrom-Json
        $results.Add([pscustomobject]@{
            SubmissionId = $accepted.submissionId
            Status = $accepted.status
            StatusUrl = $accepted.statusUrl
        })

        $content.Dispose()
        $response.Dispose()
    }

    $results | Format-Table -AutoSize
    Write-Output "Sent $($results.Count) submissions; all returned HTTP 202."
}
finally {
    $client.Dispose()
}
