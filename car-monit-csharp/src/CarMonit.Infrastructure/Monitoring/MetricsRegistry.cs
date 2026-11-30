/*
 * @description 提供与 Java MetricsRegistry 同名的并发安全轻量 counters/gauges 指标注册表。
 * @author GPT-6
 * @date 2026-11-30
 */
using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using System.Threading;

namespace CarMonit.Infrastructure.Monitoring;

/// <summary>进程内轻量指标注册表；快照按名称排序以便稳定输出。</summary>
public sealed class MetricsRegistry
{
    private readonly ConcurrentDictionary<string, LongAdder> _counters = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, AtomicGauge> _gauges = new(StringComparer.Ordinal);

    /// <summary>增加指定计数器一次。</summary>
    public void Increment(string name) => Add(name, 1);

    /// <summary>累加指定计数器。</summary>
    public void Add(string name, long delta)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (delta == 0) return;
        _counters.GetOrAdd(name, static _ => new LongAdder()).Add(delta);
    }

    /// <summary>设置一个瞬时值 gauge。</summary>
    public void SetGauge(string name, long value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        _gauges.GetOrAdd(name, static _ => new AtomicGauge()).Set(value);
    }

    /// <summary>原子增加瞬时值 gauge。</summary>
    public void AddGauge(string name, long delta)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        _gauges.GetOrAdd(name, static _ => new AtomicGauge()).Add(delta);
    }

    /// <summary>读取一个计数器当前值。</summary>
    public long Counter(string name) => _counters.TryGetValue(name, out var value) ? value.Sum() : 0L;

    /// <summary>读取一个 gauge 当前值。</summary>
    public long Gauge(string name) => _gauges.TryGetValue(name, out var value) ? value.Read() : 0L;

    /// <summary>获取排序后的计数器快照。</summary>
    public IReadOnlyDictionary<string, long> Counters() =>
        new ReadOnlyDictionary<string, long>(_counters.OrderBy(pair => pair.Key, StringComparer.Ordinal)
            .ToDictionary(pair => pair.Key, pair => pair.Value.Sum(), StringComparer.Ordinal));

    /// <summary>获取排序后的 gauge 快照。</summary>
    public IReadOnlyDictionary<string, long> Gauges() =>
        new ReadOnlyDictionary<string, long>(_gauges.OrderBy(pair => pair.Key, StringComparer.Ordinal)
            .ToDictionary(pair => pair.Key, pair => pair.Value.Read(), StringComparer.Ordinal));

    private sealed class LongAdder
    {
        private long _value;
        public void Add(long delta) => Interlocked.Add(ref _value, delta);
        public long Sum() => Interlocked.Read(ref _value);
    }

    private sealed class AtomicGauge
    {
        private long _value;
        public void Set(long value) => Interlocked.Exchange(ref _value, value);
        public void Add(long delta) => Interlocked.Add(ref _value, delta);
        public long Read() => Interlocked.Read(ref _value);
    }
}
