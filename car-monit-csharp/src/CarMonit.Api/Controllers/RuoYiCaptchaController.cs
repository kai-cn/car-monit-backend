/*
 * @description 实现 Java CaptchaController 的公开 GET /captchaImage 接口。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Domain.Contracts;
using CarMonit.Infrastructure.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CarMonit.Api.Controllers;

/// <summary>匿名访问的 RuoYi JPEG 验证码 endpoint。</summary>
/// <param name="captchaService">生成验证码并保存 Redis answer 的服务。</param>
[ApiController]
public sealed class RuoYiCaptchaController(RuoYiCaptchaService captchaService) : ControllerBase
{
    /// <summary>生成数学或字符验证码，供登录页面展示。</summary>
    /// <param name="cancellationToken">生成/Redis 操作取消信号。</param>
    /// <returns>AjaxResult.img 为 JPEG Base64，uuid 用于 POST /login。</returns>
    [AllowAnonymous]
    [HttpGet("/captchaImage")]
    public async Task<ActionResult<AjaxResult>> GetCaptcha(CancellationToken cancellationToken)
    {
        var captcha = await captchaService.GenerateAsync(cancellationToken).ConfigureAwait(false);
        var result = AjaxResult.Success();
        result["uuid"] = captcha.Uuid;
        result["img"] = captcha.ImageBase64;
        return Ok(result);
    }
}
