using CarMonit.Domain.Serialization;
using System.Text.Json.Serialization;

namespace CarMonit.Domain.Entities;

/// <summary>Field map of Java BasePlusEntityInputNew; timezone still requires runtime parity tests.</summary>
public abstract class AuditedEntity
{
    public string? Id { get; set; }
    public long? EpsId { get; set; }
    public string? DelFlag { get; set; }
    public long? CreateBy { get; set; }
    [JsonConverter(typeof(JavaTimestampJsonConverter))]
    public DateTime? CreateTime { get; set; }
    public long? UpdateBy { get; set; }
    [JsonConverter(typeof(JavaTimestampJsonConverter))]
    public DateTime? UpdateTime { get; set; }
    public int? Sort { get; set; }
    public long? TenantId { get; set; }
}
