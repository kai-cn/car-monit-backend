package com.ruoyi.web.controller.common;

import java.io.IOException;
import java.io.InputStream;
import java.util.LinkedHashMap;
import java.util.Map;
import java.util.Properties;
import java.util.regex.Pattern;

import org.springframework.beans.factory.annotation.Value;
import org.springframework.boot.autoconfigure.condition.ConditionalOnProperty;
import org.springframework.http.CacheControl;
import org.springframework.http.MediaType;
import org.springframework.http.ResponseEntity;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.RestController;

import com.ruoyi.common.annotation.Anonymous;

/**
 * 为隔离行为测试矩阵提供只读部署身份。
 *
 * <p>该端点仅在 {@code behavior-spec.identity.enabled=true} 时注册。响应只包含环境标识、
 * 目标变体和不可变构建引用，不包含业务数据或认证凭据。</p>
 */
@RestController
@Anonymous
@ConditionalOnProperty(name = "behavior-spec.identity.enabled", havingValue = "true")
public class BehaviorSpecIdentityController
{
    private static final String VARIANT = "java";

    private static final Pattern ENVIRONMENT_ID_PATTERN =
            Pattern.compile("^[A-Za-z0-9][A-Za-z0-9._:-]{0,127}$");

    private static final Pattern BUILD_REF_PATTERN = Pattern.compile(
            "^(?:[0-9a-fA-F]{40}|[0-9a-fA-F]{64}|sha256:[0-9a-fA-F]{64}|"
                    + "[A-Za-z0-9._/-]+@sha256:[0-9a-fA-F]{64})$");

    private final String environmentId;

    private final String buildRef;

    /**
     * 创建部署身份端点，并在应用启动时校验隔离环境声明。
     *
     * @param environmentId 由受保护部署环境注入的非敏感环境标识
     * @param buildRef 当前 Java 部署对应的完整 Git 提交 SHA 或 SHA-256 内容摘要
     */
    public BehaviorSpecIdentityController(
            @Value("${BEHAVIOR_SPEC_ENVIRONMENT_ID:}") String environmentId)
    {
        this(environmentId, loadEmbeddedBuildRef());
    }

    BehaviorSpecIdentityController(String environmentId, String buildRef)
    {
        if (environmentId == null || !ENVIRONMENT_ID_PATTERN.matcher(environmentId).matches())
        {
            throw new IllegalStateException("BEHAVIOR_SPEC_ENVIRONMENT_ID is missing or invalid");
        }
        if (buildRef == null || !BUILD_REF_PATTERN.matcher(buildRef).matches())
        {
            throw new IllegalStateException("BEHAVIOR_SPEC_JAVA_BUILD_REF must be an immutable commit SHA or SHA-256 digest");
        }
        this.environmentId = environmentId;
        this.buildRef = buildRef;
    }

    static String loadEmbeddedBuildRef()
    {
        try (InputStream input = BehaviorSpecIdentityController.class.getResourceAsStream("/git.properties"))
        {
            if (input == null)
            {
                return "";
            }
            Properties properties = new Properties();
            properties.load(input);
            if (!"false".equalsIgnoreCase(properties.getProperty("git.dirty", "")))
            {
                return "";
            }
            return properties.getProperty("git.commit.id.full", "");
        }
        catch (IOException exception)
        {
            throw new IllegalStateException("无法读取构建阶段生成的 git.properties", exception);
        }
    }

    /**
     * 返回当前 Java 服务的部署身份，供行为测试运行器在业务请求前核对。
     *
     * @return 仅包含 schema_version、environment_id、variant 和 build_ref 的身份对象
     */
    @GetMapping(value = "/.well-known/behavior-spec/identity", produces = MediaType.APPLICATION_JSON_VALUE)
    public ResponseEntity<Map<String, String>> getIdentity()
    {
        Map<String, String> identity = new LinkedHashMap<>();
        identity.put("schema_version", "1.0.0");
        identity.put("environment_id", environmentId);
        identity.put("variant", VARIANT);
        identity.put("build_ref", buildRef);
        return ResponseEntity.ok()
                .cacheControl(CacheControl.noStore())
                .contentType(MediaType.APPLICATION_JSON)
                .body(identity);
    }
}
