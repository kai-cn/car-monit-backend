/*
 * @description 验证 Java HS512 JWT、Fastjson LoginUser、Redis 会话过期与滑动续期语义。
 * @author GPT-6
 * @date 2026-11-29 03:48:23
 */
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CarMonit.Application.Security;
using CarMonit.Infrastructure.Security;
using NUnit.Framework;

namespace CarMonit.ContractTests;

/// <summary>验证 Java TokenService/Redis LoginUser 的跨语言兼容规则。</summary>
[TestFixture]
public sealed class RuoYiAuthenticationTests
{
    private static readonly string Secret = Convert.ToBase64String(
        Encoding.UTF8.GetBytes("0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef"));
    private const string SessionUuid = "e4216a18-461a-46e0-8f2e-f7c86b13b8c2";

    /// <summary>验证 Java HS512 token 的 login_user_key 能正确通过签名检查。</summary>
    [Test]
    public void JwtValidator_AcceptsValidJavaHs512Token()
    {
        var token = CreateToken(SessionUuid, Secret);

        var accepted = RuoYiJwtTokenValidator.TryValidate(token, Secret, out var uuid);

        Assert.That(accepted, Is.True);
        Assert.That(uuid, Is.EqualTo(SessionUuid));
    }

    /// <summary>验证无效签名、非 HS512 算法和错误密钥全部被拒绝。</summary>
    [Test]
    public void JwtValidator_RejectsTamperedOrWrongAlgorithmToken()
    {
        var token = CreateToken(SessionUuid, Secret);
        var parts = token.Split('.');
        var tampered = parts[0] + "." + parts[1] + "." + Base64Url(Encoding.UTF8.GetBytes("invalid"));

        Assert.That(RuoYiJwtTokenValidator.TryValidate(tampered, Secret, out _), Is.False);
        Assert.That(RuoYiJwtTokenValidator.TryValidate(token, Convert.ToBase64String(Encoding.UTF8.GetBytes("another-0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef")), out _), Is.False);
        Assert.That(RuoYiJwtTokenValidator.TryValidate(CreateToken(SessionUuid, Secret, "HS256"), Secret, out _), Is.False);
    }

    /// <summary>验证 Fastjson @type 元数据不会影响 LoginUser 与嵌套 SysUser 的读取。</summary>
    [Test]
    public void SessionReader_ParsesFastJsonTypeMetadataAndPermissions()
    {
        var json = CreateSessionJson(DateTimeOffset.UtcNow.AddMinutes(60).ToUnixTimeMilliseconds());

        var valid = RuoYiLoginSessionReader.TryRead(json, SessionUuid, DateTimeOffset.UtcNow, out var session);

        Assert.That(valid, Is.True);
        Assert.That(session!.UserId, Is.EqualTo("100"));
        Assert.That(session.UserName, Is.EqualTo("admin"));
        Assert.That(session.Permissions, Does.Contain("manager:bigscreen:list"));
        Assert.That(session.RoleAssignments, Has.Count.EqualTo(2));
        Assert.That(session.RoleAssignments[0].DataScope, Is.EqualTo("1"));
        Assert.That(session.RoleAssignments[1].DataScope, Is.EqualTo("4"));
        Assert.That(session.DepartmentId, Is.EqualTo("101"));
        Assert.That(session!.Roles, Does.Contain("admin"));
        Assert.That(session.TenantId, Is.EqualTo("1"));
        Assert.That(session.OrgCode, Is.EqualTo("030000011"));
    }

    /// <summary>验证会话 UUID 不匹配、过期和禁用账户会被拒绝。</summary>
    [Test]
    public void SessionReader_RejectsExpiredWrongUuidAndDisabledUser()
    {
        var expired = CreateSessionJson(DateTimeOffset.UtcNow.AddMinutes(-1).ToUnixTimeMilliseconds());
        var disabled = CreateSessionJson(DateTimeOffset.UtcNow.AddMinutes(60).ToUnixTimeMilliseconds())
            .Replace("\"status\": \"0\"", "\"status\": \"1\"", StringComparison.Ordinal);

        Assert.That(RuoYiLoginSessionReader.TryRead(expired, SessionUuid, DateTimeOffset.UtcNow, out _), Is.False);
        Assert.That(RuoYiLoginSessionReader.TryRead(CreateSessionJson(DateTimeOffset.UtcNow.AddMinutes(60).ToUnixTimeMilliseconds()),
            "d4216a18-461a-46e0-8f2e-f7c86b13b8c2", DateTimeOffset.UtcNow, out _), Is.False);
        Assert.That(RuoYiLoginSessionReader.TryRead(disabled, SessionUuid, DateTimeOffset.UtcNow, out _), Is.False);
    }

    /// <summary>保持 Java UserDetailsServiceImpl 只拒绝 delFlag 为 2 的账户判定。</summary>
    [Test]
    public void SessionReader_OnlyTreatsDeletedFlagTwoAsDeleted()
    {
        var active = CreateSessionJson(DateTimeOffset.UtcNow.AddMinutes(60).ToUnixTimeMilliseconds())
            .Replace("\"delFlag\": \"0\"", "\"delFlag\": \"1\"", StringComparison.Ordinal);
        var deleted = active.Replace("\"delFlag\": \"1\"", "\"delFlag\": \"2\"", StringComparison.Ordinal);

        Assert.That(RuoYiLoginSessionReader.TryRead(active, SessionUuid, DateTimeOffset.UtcNow, out _), Is.True);
        Assert.That(RuoYiLoginSessionReader.TryRead(deleted, SessionUuid, DateTimeOffset.UtcNow, out _), Is.False);
    }

    /// <summary>验证滑动续期只改时间字段并保留 Fastjson @type 和未知属性。</summary>
    [Test]
    public void SessionReader_RefreshPreservesFastJsonMetadataAndUnknownFields()
    {
        var json = CreateSessionJson(DateTimeOffset.UtcNow.AddMinutes(5).ToUnixTimeMilliseconds());
        var now = DateTimeOffset.UtcNow;

        var created = RuoYiLoginSessionReader.TryCreateRefreshedJson(
            json, now, 120, out var updated, out var newExpire);

        Assert.That(created, Is.True);
        Assert.That(updated, Does.Contain("\"@type\":\"com.ruoyi.common.core.domain.model.LoginUser\""));
        Assert.That(updated, Does.Contain("\"customExtension\":\"keep-me\""));
        Assert.That(newExpire, Is.GreaterThan(now.AddMinutes(119).ToUnixTimeMilliseconds()));
        Assert.That(RuoYiLoginSessionReader.TryRead(updated, SessionUuid, now, out var session), Is.True);
        Assert.That(session!.ExpireTimeUnixMs, Is.EqualTo(newExpire));
    }

    /// <summary>验证角色权限更新后只替换 LoginUser 用户/角色/permissions 快照，并保留原 Fastjson 类型和未知字段。</summary>
    [Test]
    public void SessionJsonUpdater_RefreshesRolesAndPermissionsWithoutDroppingFastJsonMetadata()
    {
        var original = CreateSessionJson(DateTimeOffset.UtcNow.AddMinutes(60).ToUnixTimeMilliseconds());
        var updatedUser = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["@type"] = "com.ruoyi.common.core.domain.entity.SysUser",
            ["userId"] = 100,
            ["userName"] = "admin",
            ["nickName"] = "更新后的管理员",
            ["deptId"] = 101,
            ["tenantId"] = 1,
            ["status"] = "0",
            ["delFlag"] = "0"
        };
        var roles = new[]
        {
            new RuoYiLoginRoleRecord("2", "部门审计员", "deptAudit", "2", "4", "0", "0")
        };
        var permissions = new HashSet<string>(["system:role:list", "system:role:edit"], StringComparer.Ordinal);

        var updated = RuoYiLoginSessionJsonUpdater.TryUpdate(
            original, updatedUser, roles, permissions, out var json);

        Assert.That(updated, Is.True);
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        Assert.That(root.GetProperty("@type").GetString(),
            Is.EqualTo("com.ruoyi.common.core.domain.model.LoginUser"));
        Assert.That(root.GetProperty("customExtension").GetString(), Is.EqualTo("keep-me"));
        Assert.That(root.GetProperty("token").GetString(), Is.EqualTo(SessionUuid));
        Assert.That(root.GetProperty("user").GetProperty("@type").GetString(),
            Is.EqualTo("com.ruoyi.common.core.domain.entity.SysUser"));
        Assert.That(root.GetProperty("user").GetProperty("nickName").GetString(), Is.EqualTo("更新后的管理员"));
        Assert.That(root.GetProperty("user").GetProperty("roles")[0].GetProperty("dataScope").GetString(),
            Is.EqualTo("4"));
        Assert.That(root.GetProperty("permissions").EnumerateArray().Select(value => value.GetString()),
            Is.EquivalentTo(permissions));
        Assert.That(root.GetProperty("expireTime").GetInt64(),
            Is.EqualTo(DateTimeOffset.UtcNow.AddMinutes(60).ToUnixTimeMilliseconds()).Within(5000));
    }

    private static string CreateSessionJson(long expireTime) =>
        $$"""
        {
          "@type": "com.ruoyi.common.core.domain.model.LoginUser",
          "token": "{{SessionUuid}}",
          "loginTime": 1764000000000,
          "expireTime": {{expireTime}},
          "customExtension": "keep-me",
          "permissions": ["manager:bigscreen:list", "manager:bigscreen:export"],
          "user": {
            "@type": "com.ruoyi.common.core.domain.entity.SysUser",
            "userId": 100,
            "userName": "admin",
            "nickName": "系统管理员",
            "roles": [
              {"roleId": 1, "roleName": "管理员", "roleKey": "admin", "roleSort": "1", "dataScope": "1", "status": "0", "delFlag": "0"},
              {"roleId": 2, "roleName": "部门管理员", "roleKey": "deptAdmin", "roleSort": "2", "dataScope": "4", "status": "0", "delFlag": "0"}
            ],
            "deptId": 101,
            "tenantId": 1,
            "orgCode": "030000011",
            "status": "0",
            "delFlag": "0"
          }
        }
        """;

    private static string CreateToken(string uuid, string secret, string algorithm = "HS512")
    {
        var header = Base64Url(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { alg = algorithm, typ = "JWT" })));
        var payload = Base64Url(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { login_user_key = uuid })));
        var input = header + "." + payload;
        var signature = HMACSHA512.HashData(Convert.FromBase64String(secret), Encoding.ASCII.GetBytes(input));
        return input + "." + Base64Url(signature);
    }

    /// <summary>验证与 Java jjwt 相同的 Base64 secret 解码规则。</summary>
    [Test]
    public void JwtValidator_RejectsRawUtf8SecretThatJavaWouldInterpretAsBase64()
    {
        var token = CreateToken(SessionUuid, Secret);

        Assert.That(RuoYiJwtTokenValidator.TryValidate(token, "raw-secret-not-base64-0123456789", out _), Is.False);
        Assert.That(RuoYiAuthenticationOptions.IsValidJwtSecret(Secret), Is.True);
        Assert.That(RuoYiAuthenticationOptions.IsValidJwtSecret("raw-secret-not-base64"), Is.False);
    }

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
