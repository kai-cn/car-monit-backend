/*
 * @description 复刻 Java BigScreenController.normalizeParam 的设备类型哨兵拆解规则。
 * @author GPT-6
 * @date 2026-11-30
 */
using CarMonit.Domain.Monitoring;

namespace CarMonit.Application.Traffic;

/// <summary>规范化大屏地图/预警的收费站、门架和服务区设备选择参数。</summary>
public static class BigScreenLocationQueryNormalizer
{
    /// <summary>规范化地图查询参数；全部路段 sentinel 清空，设备类型无编码时映射到 capture sentinel。</summary>
    /// <param name="input">页面提交的 Java CarLocationParam 字段。</param>
    /// <returns>可以传递给 BigScreen V3 API 的参数对象。</returns>
    /// <exception cref="ArgumentException">type 不为 1/2/3、但又携带设备 code 时抛出。</exception>
    public static BigScreenWarningQuery Normalize(CarLocationParam input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var roadCode = NormalizeAll(input.RoadCode);
        var sectionCode = NormalizeAll(input.SectionCode);
        var tollCode = input.TollCode;
        var gantryCode = input.GantryCode;
        var serviceAreaCode = input.Fwqbm;
        var captureType = (string?)null;

        if (!string.IsNullOrWhiteSpace(input.Type))
        {
            switch (input.Type.Trim())
            {
                case "1":
                    tollCode = string.IsNullOrWhiteSpace(input.Code) ? "StationCapture" : input.Code.Trim();
                    break;
                case "2":
                    gantryCode = string.IsNullOrWhiteSpace(input.Code) ? "GantryCapture" : input.Code.Trim();
                    break;
                case "3":
                    serviceAreaCode = string.IsNullOrWhiteSpace(input.Code) ? "ServiceAreaCapture" : input.Code.Trim();
                    break;
                default:
                    throw new ArgumentException("抓拍设备类别 type 仅支持 1 收费站、2 门架、3 服务区。", nameof(input.Type));
            }
        }
        else if (!string.IsNullOrWhiteSpace(input.Code))
        {
            throw new ArgumentException("设备编码 code 必须与 type=1/2/3 一起提供。", nameof(input.Code));
        }

        if (tollCode?.Contains("StationCapture", StringComparison.Ordinal) == true ||
            gantryCode?.Contains("GantryCapture", StringComparison.Ordinal) == true ||
            serviceAreaCode?.Contains("ServiceAreaCapture", StringComparison.Ordinal) == true)
        {
            // NOTE: 各字段的 sentinel 由 API 解析为 captureType；真实设备编码同时保留在各自字段。
            var markers = new List<string>();
            if (tollCode?.Contains("StationCapture", StringComparison.Ordinal) == true) markers.Add("StationCapture");
            if (gantryCode?.Contains("GantryCapture", StringComparison.Ordinal) == true) markers.Add("GantryCapture");
            if (serviceAreaCode?.Contains("ServiceAreaCapture", StringComparison.Ordinal) == true) markers.Add("ServiceAreaCapture");
            captureType = string.Join(',', markers);
        }

        return new BigScreenWarningQuery
        {
            RoadCode = roadCode,
            SectionCode = sectionCode,
            TollCode = tollCode,
            GantryCode = gantryCode,
            ServiceAreaCode = serviceAreaCode,
            EscapedType = input.EscapedType,
            CarNo = input.CarNoQuery,
            CaptureType = captureType,
            Limit = 100
        };
    }

    /// <summary>兼容 Java section_all 常量值 all。</summary>
    private static string? NormalizeAll(string? value) =>
        string.IsNullOrWhiteSpace(value) || value.Contains("all", StringComparison.OrdinalIgnoreCase)
            ? null
            : value.Trim().TrimEnd(',');
}
