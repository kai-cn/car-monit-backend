package com.ruoyi.web.controller.common;

import java.util.LinkedHashMap;
import java.util.Map;
import java.util.regex.Pattern;

import org.springframework.http.CacheControl;
import org.springframework.http.HttpStatus;
import org.springframework.http.ResponseEntity;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RestController;

import com.ruoyi.common.annotation.Anonymous;

/**
 * 行为基准使用的只读部署身份端点。
 *
 * <p>仅返回不可变构建摘要和隔离环境标识，不访问业务数据源，也不返回凭据或基础设施信息。
 * 环境标识未完整配置时返回 503，避免将未知版本登记为真实部署证据。</p>
 */
@RestController
@RequestMapping("/.well-known")
@Anonymous
public class BehaviorSpecBuildController
{
    private static final Pattern BUILD_REF_PATTERN =
            Pattern.compile("^(?:[0-9a-f]{40}|[0-9a-f]{64}|sha256:[0-9a-f]{64})$");
    private static final Pattern ENVIRONMENT_ID_PATTERN =
            Pattern.compile("^[A-Za-z0-9][A-Za-z0-9._:-]{0,127}$");

    @GetMapping("/behavior-spec-build")
    public ResponseEntity<Map<String, String>> getBuildIdentity()
    {
        String buildRef = System.getenv("BEHAVIOR_SPEC_BUILD_REF");
        String environmentId = System.getenv("BEHAVIOR_SPEC_ENVIRONMENT_ID");
        if (buildRef == null || !BUILD_REF_PATTERN.matcher(buildRef).matches()
                || environmentId == null || !ENVIRONMENT_ID_PATTERN.matcher(environmentId).matches())
        {
            return ResponseEntity.status(HttpStatus.SERVICE_UNAVAILABLE)
                    .cacheControl(CacheControl.noStore())
                    .build();
        }

        Map<String, String> identity = new LinkedHashMap<>();
        identity.put("schema_version", "1.0.0");
        identity.put("variant", "java");
        identity.put("build_ref", buildRef);
        identity.put("environment_id", environmentId);
        return ResponseEntity.ok().cacheControl(CacheControl.noStore()).body(identity);
    }
}
