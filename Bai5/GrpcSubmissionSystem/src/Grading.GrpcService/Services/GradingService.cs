using EduSubmit.Grpc;
using Grpc.Core;

namespace Grading.GrpcService.Services;

// Ke thua GradingServiceBase SINH tu grading.proto (GrpcServices="Server").
public sealed class GradingService : EduSubmit.Grpc.GradingService.GradingServiceBase
{
    private readonly GradeStore _store;
    private readonly ILogger<GradingService> _logger;

    public GradingService(GradeStore store, ILogger<GradingService> logger)
    {
        _store = store;
        _logger = logger;
    }

    // Diem gia lap theo do dai cau tra loi (sau Trim).
    private static (int Score, string Feedback) Evaluate(string answerText)
    {
        var normalized = answerText.Trim();
        var score = normalized.Length switch
        {
            >= 80 => 10,
            >= 40 => 8,
            >= 12 => 6,
            _ => 3
        };

        var feedback = score >= 8
            ? "Bai nop co cau tra loi ro rang, du thong tin chinh."
            : "Bai nop can bo sung lap luan va vi du cu the hon.";

        return (score, feedback);
    }

    public override Task<GradeSubmissionReply> GradeSubmission(
        GradeSubmissionRequest request,
        ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId))
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Thieu student_id."));
        }

        var (score, feedback) = Evaluate(request.AnswerText);

        // Ma SV "BENCH" chi de do byte o BT3: khong ghi log, khong luu lich su.
        if (!string.Equals(request.StudentId, "BENCH", StringComparison.Ordinal))
        {
            _store.Add(request, score, feedback);
            Console.WriteLine($"[Grading] cham bai {request.SubmissionId} cua {request.StudentId}: {score} diem");
        }

        return Task.FromResult(new GradeSubmissionReply
        {
            SubmissionId = request.SubmissionId,
            Score = score,
            Feedback = feedback,
            Grader = "Grading.GrpcService"
        });
    }

    // BT1: unary tra danh sach repeated GradeRecord.
    public override Task<HistoryReply> GetSubmissionHistory(
        HistoryRequest request,
        ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId))
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Thieu student_id."));
        }

        var reply = new HistoryReply { StudentId = request.StudentId };
        reply.Records.AddRange(_store.History(request.StudentId));
        Console.WriteLine($"[History] tra {reply.Records.Count} ban ghi cho {request.StudentId}");
        return Task.FromResult(reply);
    }

    // BT2: server streaming, doc tu Channel cua GradeStore.
    public override async Task WatchSubmissions(
        WatchRequest request,
        IServerStreamWriter<GradeRecord> responseStream,
        ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.StudentId))
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Thieu student_id."));
        }

        var (id, reader) = _store.Subscribe(request.StudentId);
        Console.WriteLine($"[luong] mo luong cho {request.StudentId}");

        try
        {
            await foreach (var record in reader.ReadAllAsync(context.CancellationToken))
            {
                await responseStream.WriteAsync(record);
                Console.WriteLine($"[luong] day bai {record.SubmissionId} cua {record.StudentId}: {record.Score} diem");
            }
        }
        catch (OperationCanceledException)
        {
            // May khach dong luong: binh thuong, khong phai loi.
        }
        finally
        {
            _store.Unsubscribe(request.StudentId, id);
            Console.WriteLine($"[luong] dong luong cua {request.StudentId}");
        }
    }
}
