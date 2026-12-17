# Script gui 10 bai nop de test BT2 (chay 3 Grading.Worker cung luc)
1..10 | ForEach-Object {
    $priority = ($_ % 3) + 1
    $body = @{
        assignmentId = 1
        studentId = "SV{0:D3}" -f $_
        answerText = "Day la bai nop thu $_ de kiem tra chia viec cho 3 worker trong EduSubmit."
        priority = $priority
    } | ConvertTo-Json

    $res = Invoke-RestMethod -Method Post -Uri "http://localhost:5000/api/submissions" -ContentType "application/json" -Body $body
    Write-Host "Da gui submissionId=$($res.submissionId), status=$($res.status), priority=$priority"
}
