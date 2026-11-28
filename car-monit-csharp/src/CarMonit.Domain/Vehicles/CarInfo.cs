using System.Text.Json;
using CarMonit.Domain.Entities;

namespace CarMonit.Domain.Vehicles;

/// <summary>Vehicle profile DTO mapped from Java com.ruoyi.manager.domain.CarInfo.</summary>
public sealed class CarInfo : AuditedEntity
{
    public string? CarNo { get; set; }
    public string? CarType { get; set; }
    public string? CarVehicle { get; set; }
    public long? CarNum { get; set; }
    public string? EscapedType { get; set; }
    public string? EscapedTypeName { get; set; }
    public decimal? EscapedAmount { get; set; }
    public long? EscapedNum { get; set; }
    public decimal? ReturnAmount { get; set; }
    public decimal? TotalAmount { get; set; }
    public decimal? ChargeAmount { get; set; }
    public decimal? DifAmount { get; set; }
    public string? AuitOrgId { get; set; }
    public string? AuitOrgName { get; set; }
    public string? IsWhite { get; set; }
    public string? WhiteRemark { get; set; }
    public string? FileIds { get; set; }
    public string? Brand { get; set; }
    public string? PlateColor { get; set; }
    public string? PlateType { get; set; }
    public string? CarColor { get; set; }
    public string? DataSource { get; set; }
    public string? DataSourceName { get; set; }
    public DateOnly? LastPassTime { get; set; }
    public string? LastPassPicture { get; set; }
    public string? LastPassType { get; set; }
    public string? LastPassAddress { get; set; }
    public string? LastPassLongitude { get; set; }
    public string? LastPassLatitude { get; set; }
    public string? LastPassCardirection { get; set; }
    public string? RoadSectionId { get; set; }
    public string? SectionCode { get; set; }
    public string? RoadSectionName { get; set; }
    public DateOnly? NextPassTime { get; set; }
    public string? NextPassType { get; set; }
    public string? NextPassAddress { get; set; }
    public string? NextPassLongitude { get; set; }
    public string? NextPassLatitude { get; set; }
    public string? TrackId { get; set; }
    public string? TrackJosn { get; set; }
    public string? OrgId { get; set; }
    public string? OrgCode { get; set; }
    public string? OrgName { get; set; }
    public string? GantryCode { get; set; }
    public string? RoadCode { get; set; }
    public string? RoadName { get; set; }
    public string? TollCode { get; set; }
    public string? TollName { get; set; }
    public string? LinkName { get; set; }
    public string? LinkPhone { get; set; }
    public string? Fwqbm { get; set; }
    public string? Fwqmc { get; set; }
    public string? BackCol1 { get; set; }
    public string? BackCol2 { get; set; }
    public string? Status { get; set; }
    public string? Remark { get; set; }
    public string? ApplyTime1 { get; set; }
    public string? ApplyTime2 { get; set; }
    public string? CarNoQuery { get; set; }
    public string? CreateTimeStr { get; set; }
    public string? CreateInfo { get; set; }
    public IReadOnlyList<JsonElement>? TrailList { get; set; }
    public string? Flag { get; set; }
}
