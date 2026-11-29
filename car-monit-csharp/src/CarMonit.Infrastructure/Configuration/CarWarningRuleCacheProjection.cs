using CarMonit.Domain.Warnings;

namespace CarMonit.Infrastructure.Configuration;

/// <summary>将数据库预警规则聚合为 Java 消费端的 userId + noticeType + noticeRangeId 映射。</summary>
public static class CarWarningRuleCacheProjection
{
    /// <summary>按 Java cacheWarningRule 分组生成目标 Redis 键值。</summary>
    /// <param name="rules">数据库有效预警规则。</param>
    /// <returns>key 为 car_warning_rule:{userId}type{noticeType}，value 保持数据库顺序和原始重复项。</returns>
    public static IReadOnlyDictionary<string, IReadOnlyList<string>> Build(
        IEnumerable<CarWarningRule> rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        var result = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var rule in rules)
        {
            if (string.IsNullOrWhiteSpace(rule.NoticeUserId) ||
                string.IsNullOrWhiteSpace(rule.NoticeRangeId) ||
                string.IsNullOrWhiteSpace(rule.NoticeType))
            {
                continue;
            }

            var userIds = SplitLegacyList(rule.NoticeUserId);
            var rangeIds = SplitLegacyList(rule.NoticeRangeId);
            foreach (var userId in userIds)
            {
                if (string.IsNullOrWhiteSpace(userId))
                {
                    continue;
                }

                var key = $"car_warning_rule:{userId}type{rule.NoticeType.Trim()}";
                if (!result.TryGetValue(key, out var ranges))
                {
                    ranges = [];
                    result.Add(key, ranges);
                }

                // Java appends every range value from each matching rule; duplicates and rule order are significant.
                ranges.AddRange(rangeIds);
            }
        }

        return result.ToDictionary(
            pair => pair.Key,
            pair => (IReadOnlyList<string>)pair.Value,
            StringComparer.Ordinal);
    }

    private static IReadOnlyList<string> SplitLegacyList(string value) =>
        value.Trim().TrimEnd(',').Split(',', StringSplitOptions.TrimEntries);
}
