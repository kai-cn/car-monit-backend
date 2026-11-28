/*
 * @description 定义三张大表异步展示字段/全字段导出的请求与任务状态模型。
 * @author GPT-6
 * @date 2026-11-29 03:48:23
 */

namespace CarMonit.Application.Traffic;

/// <summary>异步导出任务请求。</summary>
public sealed record TrafficExportRequest
{
    /// <summary>要导出的事实表。</summary>
    public TrafficDataTable Table { get; init; }

    /// <summary>开始时间。</summary>
    /// <value>必填，Asia/Shanghai 时间口径。</value>
    public required string StartTime { get; init; }

    /// <summary>结束时间。</summary>
    /// <value>必填，最大时间范围 365 天。</value>
    public required string EndTime { get; init; }

    /// <summary>导出路径类型。</summary>
    /// <value>display 表示 ES PIT 展示字段；full 表示 GaussDB 游标的全字段异步导出。</value>
    public string Mode { get; init; } = "display";

    /// <summary>需要输出的列字段名集合。</summary>
    /// <value>仅 display 模式使用；实际允许列由 API 端按表白名单校验。</value>
    public IReadOnlyList<string> Fields { get; init; } = Array.Empty<string>();

    /// <summary>车牌、名称或维度编码筛选。</summary>
    /// <value>key 为 platenumber/vehicleplate/carNo/orgname/sectionname/roadname/gantryname/tollname 或维度 code。</value>
    public IReadOnlyDictionary<string, string> FuzzyFields { get; init; } =
        new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>导出用途说明。</summary>
    /// <value>可选；用于 API 审计和审批流程记录。</value>
    public string? Purpose { get; init; }
}

/// <summary>导出任务提交结果。</summary>
public sealed class TrafficExportTask
{
    /// <summary>由 API 创建的异步任务 ID。</summary>
    public string TaskId { get; init; } = "";

    /// <summary>API 返回的业务状态码。</summary>
    public int Code { get; init; } = 200;

    /// <summary>任务提交响应消息。</summary>
    public string? Message { get; init; }

    /// <summary>API 归一化后的数据类型。</summary>
    public string? Type { get; init; }

    /// <summary>API 接收的导出模式。</summary>
    public string? Mode { get; init; }
}

/// <summary>导出任务状态。</summary>
public sealed class TrafficExportTaskStatus
{
    /// <summary>任务处理状态。</summary>
    /// <value>done、running、failed 等具体状态以 API 返回值为准。</value>
    public string Status { get; init; } = "";

    /// <summary>已导出的记录数。</summary>
    public long? TotalExported { get; init; }

    /// <summary>导出文件分片数。</summary>
    public int? FilePartCount { get; init; }

    /// <summary>任务提交时间的 Unix 毫秒值。</summary>
    public long? SubmitTime { get; init; }

    /// <summary>任务结束时间的 Unix 毫秒值。</summary>
    public long? EndTime { get; init; }

    /// <summary>导出模式。</summary>
    public string? Mode { get; init; }

    /// <summary>数据表类型。</summary>
    public string? Type { get; init; }

    /// <summary>API 返回的预估或实际总行数。</summary>
    public long? TotalRows { get; init; }

    /// <summary>任务失败信息；调用方展示前必须确认其不含敏感数据。</summary>
    public string? Error { get; init; }
}

/// <summary>持有未缓冲 HTTP 响应的 gzip 文件下载流。</summary>
public sealed class TrafficExportDownload : IDisposable
{
    private readonly IDisposable _responseOwner;
    private readonly CancellationTokenSource _timeoutOwner;
    private bool _disposed;

    /// <summary>创建流式导出文件包装对象。</summary>
    /// <param name="content">响应内容流，由该对象负责释放。</param>
    /// <param name="fileName">安全处理后的下载文件名。</param>
    /// <param name="contentType">API 返回的内容类型。</param>
    /// <param name="contentLength">内容长度；未知时为 null。</param>
    /// <param name="responseOwner">持有底层 HTTP 响应的释放对象。</param>
    /// <param name="timeoutOwner">下载全程使用的超时与调用方取消令牌；由下载对象释放。</param>
    public TrafficExportDownload(
        Stream content,
        string fileName,
        string contentType,
        long? contentLength,
        IDisposable responseOwner,
        CancellationTokenSource timeoutOwner)
    {
        ArgumentNullException.ThrowIfNull(content);
        Content = new TrafficExportTimeoutStream(
            content,
            (timeoutOwner ?? throw new ArgumentNullException(nameof(timeoutOwner))).Token);
        FileName = fileName ?? throw new ArgumentNullException(nameof(fileName));
        ContentType = contentType ?? throw new ArgumentNullException(nameof(contentType));
        ContentLength = contentLength;
        _responseOwner = responseOwner ?? throw new ArgumentNullException(nameof(responseOwner));
        _timeoutOwner = timeoutOwner;
    }

    /// <summary>下载文件内容流。</summary>
    /// <value>必须顺序消费；不要复制到大块内存缓冲区。</value>
    public Stream Content { get; }

    /// <summary>建议下载文件名。</summary>
    /// <value>由 API 响应头或任务 ID 推导。</value>
    public string FileName { get; }

    /// <summary>下载内容 MIME 类型。</summary>
    /// <value>通常为 application/gzip。</value>
    public string ContentType { get; }

    /// <summary>下载内容字节长度。</summary>
    /// <value>响应未提供 Content-Length 时为 null。</value>
    public long? ContentLength { get; }

    /// <summary>释放响应流和底层 HTTP 响应。</summary>
    /// <inheritdoc/>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        try
        {
            Content.Dispose();
        }
        finally
        {
            try
            {
                _responseOwner.Dispose();
            }
            finally
            {
                _timeoutOwner.Dispose();
            }
        }
    }
}

/// <summary>在异步读取时持续应用 HTTP 下载期限和原始调用方的取消信号。</summary>
internal sealed class TrafficExportTimeoutStream(Stream inner, CancellationToken timeoutToken) : Stream
{
    public override bool CanRead => inner.CanRead;
    public override bool CanSeek => false;
    public override bool CanWrite => false;
    public override long Length => throw new NotSupportedException();
    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
    public override void Flush() => throw new NotSupportedException();
    public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, count);
    public override int Read(Span<byte> buffer) => inner.Read(buffer);
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    public override async ValueTask<int> ReadAsync(
        Memory<byte> buffer,
        CancellationToken cancellationToken = default)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(
            timeoutToken, cancellationToken);
        return await inner.ReadAsync(buffer, linked.Token).ConfigureAwait(false);
    }

    public override Task<int> ReadAsync(
        byte[] buffer,
        int offset,
        int count,
        CancellationToken cancellationToken) =>
        ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            inner.Dispose();
        }

        base.Dispose(disposing);
    }

    public override async ValueTask DisposeAsync()
    {
        await inner.DisposeAsync().ConfigureAwait(false);
        GC.SuppressFinalize(this);
    }
}
