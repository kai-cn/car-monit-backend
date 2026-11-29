using System.Data.Common;
using System.Globalization;
using CarMonit.Application.Abstractions;

namespace CarMonit.Infrastructure.Persistence;

/// <summary>从 MySQL ods_szdn_toll 表读取收费站名称和内部编码。</summary>
/// <param name="connectionFactory">后台 MySQL 连接工厂。</param>
/// <remarks>对应 Java selectOdsSzdnTollListNew，只选 distinct toll_code、toll_name，不读取 ODS 大字段。</remarks>
public sealed class OdsSzdnTollLookup(IDbConnectionFactory connectionFactory) : IOdsSzdnTollLookup
{
    /// <inheritdoc/>
    public async Task<IReadOnlyDictionary<string, string>> GetTollNameToCodeAsync(
        CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT DISTINCT toll_code, toll_name
            FROM ods_szdn_toll
            WHERE toll_code IS NOT NULL AND toll_code <> ''
              AND toll_name IS NOT NULL AND toll_name <> ''
            ORDER BY toll_name
            """;

        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            var name = Convert.ToString(reader["toll_name"], CultureInfo.InvariantCulture)?.Trim();
            var code = Convert.ToString(reader["toll_code"], CultureInfo.InvariantCulture)?.Trim();
            if (!string.IsNullOrWhiteSpace(name) && !string.IsNullOrWhiteSpace(code))
            {
                // Java Map.put keeps the last row for a duplicated station display name.
                result[name] = code;
            }
        }

        return result;
    }
}
