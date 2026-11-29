namespace CarMonit.Infrastructure.Configuration;

/// <summary>封装 Java 异常流水导入中的车牌与车型/车种代码转换规则。</summary>
public static class CarExceptRecordImportRules
{
    /// <summary>按旧 Java import 规则将交易车型代码映射为车种代码。</summary>
    /// <param name="carType">车型字典转换后的代码。</param>
    /// <returns>1 客车、2 货车、3 专项作业车；其他代码统一映射 99。</returns>
    public static string MapCarVehicle(string? carType) => carType switch
    {
        "1" or "2" or "3" or "4" => "1",
        "11" or "12" or "13" or "14" or "15" or "16" => "2",
        "21" or "22" or "23" or "24" or "25" or "26" => "3",
        _ => "99"
    };

    /// <summary>拆分 Java 导入车牌字段中可选的下划线车牌颜色后缀。</summary>
    /// <param name="rawPlate">原始格式，例如“赣A12345_蓝牌”。</param>
    /// <returns>去除车牌空白后的车牌号和颜色后缀；无后缀时颜色为空。</returns>
    public static (string CarNo, string PlateColorLabel) SplitPlateColor(string? rawPlate)
    {
        var value = (rawPlate ?? "").Trim();
        var separator = value.IndexOf('_');
        var carNo = separator < 0 ? value : value[..separator];
        var color = separator < 0 || separator == value.Length - 1 ? "" : value[(separator + 1)..];
        return (
            new string(carNo.Where(character => !char.IsWhiteSpace(character)).ToArray()),
            color.Trim());
    }
}
