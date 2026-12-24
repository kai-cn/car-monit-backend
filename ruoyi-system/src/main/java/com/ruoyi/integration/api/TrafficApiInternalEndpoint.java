package com.ruoyi.integration.api;

import java.net.URI;

/**
 * backend → api 机器调用的内部端点映射与目标识别。
 *
 * <p>api 的 {@code /base/**} 按 ADR-009 只接受 Portal 用户 JWT；backend 以机器身份调用时，
 * 统一把 {@code /base/**} 与 {@code /manager/fwqclls/**} 重写到
 * {@code /api/v1/internal/**}（由 api 的 InternalEndpointGuardConfig 校验
 * {@code X-Internal-Token}），其余 {@code /api/v3/**}、{@code /api/v1/large/**} 等
 * 原有内部路径保持不变。</p>
 */
public final class TrafficApiInternalEndpoint
{
    public static final String INTERNAL_PREFIX = "/api/v1/internal";

    public static final String TOKEN_HEADER = "X-Internal-Token";

    private TrafficApiInternalEndpoint()
    {
    }

    /**
     * 把面向用户的旧路径映射到机器内部路径；已是内部路径或非业务前缀的路径原样返回。
     */
    public static String toInternalPath(String path)
    {
        if (path == null || path.isEmpty())
        {
            return path;
        }
        if (path.startsWith("/base/") || path.equals("/base")
                || path.startsWith("/manager/fwqclls/") || path.equals("/manager/fwqclls"))
        {
            return INTERNAL_PREFIX + path;
        }
        return path;
    }

    /**
     * 判断目标地址是否指向配置的 api 服务（host + 有效端口一致），避免把内部令牌发给第三方服务。
     */
    public static boolean isApiTarget(String baseUrl, String host, int port)
    {
        if (baseUrl == null || baseUrl.trim().isEmpty() || host == null || host.isEmpty())
        {
            return false;
        }
        try
        {
            URI base = URI.create(baseUrl.trim());
            String baseHost = base.getHost();
            if (baseHost == null || !baseHost.equalsIgnoreCase(host))
            {
                return false;
            }
            return effectivePort(base) == effectivePort(port, base.getScheme());
        }
        catch (RuntimeException e)
        {
            return false;
        }
    }

    private static int effectivePort(URI uri)
    {
        return effectivePort(uri.getPort(), uri.getScheme());
    }

    private static int effectivePort(int port, String scheme)
    {
        if (port > 0)
        {
            return port;
        }
        return "https".equalsIgnoreCase(scheme) || "wss".equalsIgnoreCase(scheme) ? 443 : 80;
    }
}
