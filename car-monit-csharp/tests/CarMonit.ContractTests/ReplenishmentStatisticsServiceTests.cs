/*
 * @description 验证补缴统计服务对逃费类型字典补齐零值行并正确映射显示标签。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Entities;
using CarMonit.Domain.Replenishments;
using CarMonit.Infrastructure.Configuration;
using NUnit.Framework;

namespace CarMonit.ContractTests;

/// <summary>补缴统计服务单元测试。</summary>
[TestFixture]
public sealed class ReplenishmentStatisticsServiceTests
{
    /// <summary>验证缺少流水数据的启用逃费类型仍以零金额/零车牌数返回。</summary>
    [Test]
    public async Task EscapeStatistics_IncludesDictionaryTypesWithoutRecords()
    {
        var repository=new FakeStatisticsRepository
        {
            EscapeRows=[
                new ReplenishmentEscapeStat
                {
                    EscapedType="10",
                    Number=3,
                    EscapedAmount=125.50m
                }
            ]
        };
        var dictionary=new FakeDictionaryService
        {
            Rows=[
                new SysDictData{DictCode=1,DictType="escaped_type",DictValue="10",DictLabel="入口少轴",Status="0"},
                new SysDictData{DictCode=2,DictType="escaped_type",DictValue="20",DictLabel="屏蔽车牌",Status="0"},
                new SysDictData{DictCode=3,DictType="escaped_type",DictValue="30",DictLabel="货车客标",Status="0"}
            ]
        };
        var service=new ReplenishmentStatisticsService(repository,dictionary);

        var result=await service.GetEscapeStatisticsAsync(new ReplenishmentStatisticsQuery
        {
            ApplyTime1="2026-01-01",
            ApplyTime2="2026-01-31",
            OrgCode="030000"
        });

        Assert.That(dictionary.LastRequestedType,Is.EqualTo("escaped_type"));
        Assert.That(result,Has.Count.EqualTo(3));
        Assert.That(result[0].EscapedType,Is.EqualTo("10"));
        Assert.That(result[0].EscapedTypeName,Is.EqualTo("入口少轴"));
        Assert.That(result[0].Number,Is.EqualTo(3));
        Assert.That(result[0].EscapedAmount,Is.EqualTo(125.50m));
        Assert.That(result[1].EscapedTypeName,Is.EqualTo("屏蔽车牌"));
        Assert.That(result[1].Number,Is.Zero);
        Assert.That(result[1].EscapedAmount,Is.Zero);
        Assert.That(result[2].EscapedType,Is.EqualTo("30"));
        Assert.That(result[2].Number,Is.Zero);
    }

    /// <summary>验证字典服务暂时无数据时保留数据库返回行，不把有效汇总清空。</summary>
    [Test]
    public async Task EscapeStatistics_WhenDictionaryEmpty_PreservesDatabaseRows()
    {
        var repository=new FakeStatisticsRepository
        {
            EscapeRows=[
                new ReplenishmentEscapeStat{EscapedType="99",Number=1,EscapedAmount=9m}
            ]
        };
        var service=new ReplenishmentStatisticsService(repository,new FakeDictionaryService());

        var result=await service.GetEscapeStatisticsAsync(new ReplenishmentStatisticsQuery());

        Assert.That(result,Has.Count.EqualTo(1));
        Assert.That(result[0].EscapedType,Is.EqualTo("99"));
        Assert.That(result[0].Number,Is.EqualTo(1));
    }

    private sealed class FakeStatisticsRepository : IReplenishmentStatisticsRepository
    {
        public IReadOnlyList<ReplenishmentEscapeStat> EscapeRows { get; init; }=[];
        public Task<IReadOnlyList<ReplenishmentEscapeStat>> GetEscapeStatisticsAsync(
            ReplenishmentStatisticsQuery query,CancellationToken cancellationToken=default)=>
            Task.FromResult(EscapeRows);
        public Task<ReplenishmentSummaryStat> GetConfirmSummaryAsync(
            ReplenishmentStatisticsQuery query,CancellationToken cancellationToken=default)=>
            Task.FromResult(new ReplenishmentSummaryStat());
        public Task<ReplenishmentSummaryStat> GetAuditSummaryAsync(
            ReplenishmentStatisticsQuery query,CancellationToken cancellationToken=default)=>
            Task.FromResult(new ReplenishmentSummaryStat());
        public Task<IReadOnlyList<PcCarStatistics>> GetPcCarStatisticsAsync(
            ReplenishmentStatisticsQuery query,CancellationToken cancellationToken=default)=>
            Task.FromResult<IReadOnlyList<PcCarStatistics>>([]);
        public Task<IReadOnlyList<ReplenishmentIncomeStat>> GetIncomeStatisticsAsync(
            ReplenishmentStatisticsQuery query,CancellationToken cancellationToken=default)=>
            Task.FromResult<IReadOnlyList<ReplenishmentIncomeStat>>([]);
        public Task<IReadOnlyList<PcIncomeStatistics>> GetPcIncomeStatisticsAsync(
            ReplenishmentStatisticsQuery query,CancellationToken cancellationToken=default)=>
            Task.FromResult<IReadOnlyList<PcIncomeStatistics>>([]);
        public Task<(IReadOnlyList<ReplenishmentIncomeDetail> Rows,long Total)> GetIncomeDetailsAsync(
            ReplenishmentStatisticsQuery query,int pageNum,int pageSize,CancellationToken cancellationToken=default)=>
            Task.FromResult<(IReadOnlyList<ReplenishmentIncomeDetail>,long)>(([],0));
    }

    private sealed class FakeDictionaryService : ISysDictDataService
    {
        public IReadOnlyList<SysDictData> Rows { get; init; }=[];
        public string? LastRequestedType { get; private set; }
        public Task<IReadOnlyList<SysDictData>> QueryAsync(
            SysDictDataQuery query,CancellationToken cancellationToken=default)=>
            Task.FromResult(Rows);
        public Task<(IReadOnlyList<SysDictData> Rows,long Total)> QueryPageAsync(
            SysDictDataQuery query,int pageNum,int pageSize,CancellationToken cancellationToken=default)=>
            Task.FromResult<(IReadOnlyList<SysDictData>,long)>((Rows,Rows.Count));
        public Task<SysDictData?> FindByIdAsync(long dictCode,CancellationToken cancellationToken=default)=>
            Task.FromResult(Rows.FirstOrDefault(row=>row.DictCode==dictCode));
        public Task<IReadOnlyList<SysDictData>> FindByTypeAsync(
            string dictType,CancellationToken cancellationToken=default)
        {
            LastRequestedType=dictType;
            return Task.FromResult<IReadOnlyList<SysDictData>>(
                Rows.Where(row=>row.DictType==dictType&&row.Status=="0").ToArray());
        }
        public Task<IReadOnlyList<SysDictData>> FindByTypesAsync(
            string dictTypes,CancellationToken cancellationToken=default)=>
            Task.FromResult(Rows);
        public Task<string?> FindLabelAsync(
            string dictType,string dictValue,CancellationToken cancellationToken=default)=>
            Task.FromResult(Rows.FirstOrDefault(row=>row.DictType==dictType&&row.DictValue==dictValue)?.DictLabel);
        public Task<long> CreateAsync(SysDictData item,CancellationToken cancellationToken=default)=>
            Task.FromResult(1L);
        public Task<bool> UpdateAsync(SysDictData item,CancellationToken cancellationToken=default)=>
            Task.FromResult(true);
        public Task<int> DeleteAsync(IReadOnlyList<long> dictCodes,CancellationToken cancellationToken=default)=>
            Task.FromResult(dictCodes.Count);
    }
}
