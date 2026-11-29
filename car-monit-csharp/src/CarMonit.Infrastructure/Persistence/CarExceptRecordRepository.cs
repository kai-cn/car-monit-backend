/*
 * @description 通过参数化 ADO.NET SQL 维护 car_except_record 异常追缴记录。
 * @author GPT-6
 * @date 2026-11-29
 */
using System.Data;
using System.Data.Common;
using System.Globalization;
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Vehicles;

namespace CarMonit.Infrastructure.Persistence;

/// <summary>异常追缴记录仓储。</summary>
/// <param name="connectionFactory">管理数据库连接工厂。</param>
public sealed partial class CarExceptRecordRepository(IDbConnectionFactory connectionFactory) : ICarExceptRecordRepository
{
    private const string Columns = "t.`id`, t.`car_id`, t.`car_no`, t.`car_type`, t.`car_vehicle`, t.`car_num`, t.`pass_type`, t.`in_station_id`, t.`in_station`, t.`in_time`, t.`out_station_id`, t.`out_station`, t.`out_time`, t.`total_amount`, t.`charge_amount`, t.`dif_amount`, t.`escaped_type`, t.`confirm_id`, t.`remark`, t.`back_col1`, t.`back_col2`, t.`status`, t.`sort`, t.`eps_id`, t.`del_flag`, t.`create_by`, t.`create_time`, t.`update_by`, t.`update_time`, t.`tenant_id`";

    /// <inheritdoc/>
    public async Task<IReadOnlyList<CarExceptRecord>> QueryAsync(CarExceptRecordQuery query, CancellationToken cancellationToken = default)
    {
        var parts = CarExceptRecordSqlBuilder.Build(query);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT " + Columns + ", CONCAT(sd.dept_name, ' ', su.nick_name) AS create_info " + parts.FromSql + " " + parts.WhereSql + " " + parts.OrderBySql;
        AddParameters(command, parts.Parameters);
        return await ReadRowsAsync(command, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<(IReadOnlyList<CarExceptRecord> Rows, long Total)> QueryPageAsync(CarExceptRecordQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default)
    {
        var parts = CarExceptRecordSqlBuilder.Build(query);
        var size = Math.Clamp(pageSize, 1, 200);
        var offset = checked((long)(Math.Max(1, pageNum) - 1) * size);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var countCommand = connection.CreateCommand();
        countCommand.CommandText = "SELECT COUNT(1) " + parts.FromSql + " " + parts.WhereSql;
        AddParameters(countCommand, parts.Parameters);
        var total = Convert.ToInt64(await countCommand.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false) ?? 0L, CultureInfo.InvariantCulture);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT " + Columns + ", CONCAT(sd.dept_name, ' ', su.nick_name) AS create_info " + parts.FromSql + " " + parts.WhereSql + " " + parts.OrderBySql + " LIMIT @pageSize OFFSET @offset";
        AddParameters(command, parts.Parameters);
        AddParameter(command, "@pageSize", size);
        AddParameter(command, "@offset", offset);
        return (await ReadRowsAsync(command, cancellationToken).ConfigureAwait(false), total);
    }

    /// <inheritdoc/>
    public async Task<CarExceptRecord?> FindByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT " + Columns + ", CONCAT(sd.dept_name, ' ', su.nick_name) AS create_info FROM car_except_record t LEFT JOIN sys_user su ON su.user_id = t.create_by LEFT JOIN sys_dept sd ON sd.dept_id = t.eps_id WHERE t.id = @id LIMIT 1";
        AddParameter(command, "@id", id);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        return await reader.ReadAsync(cancellationToken).ConfigureAwait(false) ? Map(reader) : null;
    }

    private static async Task<IReadOnlyList<CarExceptRecord>> ReadRowsAsync(DbCommand command, CancellationToken cancellationToken)
    {
        var rows = new List<CarExceptRecord>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false)) rows.Add(Map(reader));
        return rows;
    }

    private static CarExceptRecord Map(DbDataReader reader) => new()
    {
        Id = ReadString(reader, "id"),
        CarId = ReadString(reader, "car_id"),
        CarNo = ReadString(reader, "car_no"),
        CarType = ReadString(reader, "car_type"),
        CarVehicle = ReadString(reader, "car_vehicle"),
        CarNum = ReadInt(reader, "car_num"),
        PassType = ReadString(reader, "pass_type"),
        InStationId = ReadString(reader, "in_station_id"),
        InStation = ReadString(reader, "in_station"),
        InTime = ReadDateTime(reader, "in_time"),
        OutStationId = ReadString(reader, "out_station_id"),
        OutStation = ReadString(reader, "out_station"),
        OutTime = ReadDateTime(reader, "out_time"),
        TotalAmount = ReadDecimal(reader, "total_amount"),
        ChargeAmount = ReadDecimal(reader, "charge_amount"),
        DifAmount = ReadDecimal(reader, "dif_amount"),
        EscapedType = ReadString(reader, "escaped_type"),
        ConfirmId = ReadString(reader, "confirm_id"),
        Remark = ReadString(reader, "remark"),
        BackCol1 = ReadString(reader, "back_col1"),
        BackCol2 = ReadString(reader, "back_col2"),
        Status = ReadString(reader, "status"),
        Sort = ReadInt(reader, "sort"),
        EpsId = ReadLong(reader, "eps_id"),
        DelFlag = ReadString(reader, "del_flag"),
        CreateBy = ReadLong(reader, "create_by"),
        CreateTime = ReadDateTime(reader, "create_time"),
        UpdateBy = ReadLong(reader, "update_by"),
        UpdateTime = ReadDateTime(reader, "update_time"),
        TenantId = ReadLong(reader, "tenant_id"),
        CreateInfo = ReadString(reader, "create_info")
    };

    private static string? ReadString(DbDataReader r, string n) => r[n] is DBNull ? null : Convert.ToString(r[n], CultureInfo.InvariantCulture);
    private static DateTime? ReadDateTime(DbDataReader r, string n) => r[n] is DBNull ? null : Convert.ToDateTime(r[n], CultureInfo.InvariantCulture);
    private static decimal? ReadDecimal(DbDataReader r, string n) => r[n] is DBNull ? null : Convert.ToDecimal(r[n], CultureInfo.InvariantCulture);
    private static long? ReadLong(DbDataReader r, string n) => r[n] is DBNull ? null : Convert.ToInt64(r[n], CultureInfo.InvariantCulture);
    private static int? ReadInt(DbDataReader r, string n) => r[n] is DBNull ? null : Convert.ToInt32(r[n], CultureInfo.InvariantCulture);

    private static void AddParameters(DbCommand command, IReadOnlyDictionary<string, object?> values)
    {
        foreach (var pair in values) AddParameter(command, pair.Key, pair.Value ?? DBNull.Value);
    }

    private static void AddParameter(DbCommand command, string name, object value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }
}
