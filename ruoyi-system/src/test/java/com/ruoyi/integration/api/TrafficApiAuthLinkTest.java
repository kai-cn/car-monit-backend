package com.ruoyi.integration.api;

import com.dtflys.forest.config.ForestConfiguration;
import com.dtflys.forest.http.ForestRequest;
import com.fasterxml.jackson.databind.ObjectMapper;
import com.sun.net.httpserver.HttpServer;
import org.junit.jupiter.api.Test;

import java.lang.reflect.Field;
import java.net.InetSocketAddress;
import java.nio.charset.StandardCharsets;
import java.util.Map;
import java.util.concurrent.atomic.AtomicReference;

import static org.junit.jupiter.api.Assertions.*;

/**
 * backend → api 机器鉴权链路单测：
 * RestTemplate 与 Forest 两条通道都自动注入 X-Internal-Token 并改写为 /api/v1/internal/**，
 * 非 api 主机不注入令牌。
 */
class TrafficApiAuthLinkTest
{
    @Test
    void pathMappingOnlyTargetsBusinessBasePaths()
    {
        assertEquals("/api/v1/internal/base/snapshotflow/list",
                TrafficApiInternalEndpoint.toInternalPath("/base/snapshotflow/list"));
        assertEquals("/api/v1/internal/manager/fwqclls/12",
                TrafficApiInternalEndpoint.toInternalPath("/manager/fwqclls/12"));
        assertEquals("/api/v3/traffic/list",
                TrafficApiInternalEndpoint.toInternalPath("/api/v3/traffic/list"));
        assertEquals("/api/v1/large/export/status/t1",
                TrafficApiInternalEndpoint.toInternalPath("/api/v1/large/export/status/t1"));
        // 已带内部前缀不会二次拼接
        assertEquals("/api/v1/internal/base/a",
                TrafficApiInternalEndpoint.toInternalPath("/api/v1/internal/base/a"));
    }

    @Test
    void isApiTargetMatchesHostAndPortOnly() throws Exception
    {
        assertTrue(TrafficApiInternalEndpoint.isApiTarget("http://127.0.0.1:9902", "127.0.0.1", 9902));
        assertFalse(TrafficApiInternalEndpoint.isApiTarget("http://127.0.0.1:9902", "127.0.0.1", 8080));
        assertFalse(TrafficApiInternalEndpoint.isApiTarget("http://127.0.0.1:9902", "127.0.0.2", 9902));
    }

    @Test
    void restTemplateSendsTokenAndRewritesPath() throws Exception
    {
        AtomicReference<String> seenPath = new AtomicReference<>();
        AtomicReference<String> seenToken = new AtomicReference<>();
        HttpServer server = HttpServer.create(new InetSocketAddress("127.0.0.1", 0), 0);
        server.createContext("/", exchange -> {
            seenPath.set(exchange.getRequestURI().getRawPath() + "?" + exchange.getRequestURI().getRawQuery());
            seenToken.set(exchange.getRequestHeaders().getFirst("X-Internal-Token"));
            byte[] body = "{\"code\":200,\"total\":0,\"rows\":[]}".getBytes(StandardCharsets.UTF_8);
            exchange.sendResponseHeaders(200, body.length);
            exchange.getResponseBody().write(body);
            exchange.close();
        });
        server.start();
        try
        {
            TrafficApiProperties props = new TrafficApiProperties();
            TrafficApiHttpClient client = new TrafficApiHttpClient(props, new ObjectMapper());
            setField(client, "baseUrl", "http://127.0.0.1:" + server.getAddress().getPort());
            setField(client, "internalToken", "secret-token-123");
            client.init();

            ApiHttpResult<Map<String, Object>> resp = client.get(TrafficApiScenario.LIST,
                    "/base/snapshotflow/list", Map.of("carNo", "赣A12345"),
                    new com.fasterxml.jackson.core.type.TypeReference<Map<String, Object>>() { });
            assertEquals(200, resp.getStatus());
            assertEquals("/api/v1/internal/base/snapshotflow/list?carNo=%E8%B5%A3A12345", seenPath.get());
            assertEquals("secret-token-123", seenToken.get());

            // 原本已是内部端点的路径不重复加前缀，但仍带令牌
            client.get(TrafficApiScenario.TRAIL, "/api/v3/traffic/ping", null, Object.class);
            assertTrue(seenPath.get().startsWith("/api/v3/traffic/ping"));
            assertEquals("secret-token-123", seenToken.get());
        }
        finally
        {
            server.stop(0);
        }
    }

    @Test
    void forestInterceptorRewritesOnlyApiTarget() throws Exception
    {
        TrafficApiForestInterceptor interceptor =
                new TrafficApiForestInterceptor("http://127.0.0.1:19902", "forest-token-9");
        ForestConfiguration configuration = ForestConfiguration.createConfiguration();
        ForestRequest<?> apiReq = new ForestRequest<>(configuration);
        apiReq.url(new com.dtflys.forest.http.ForestURL(
                new java.net.URL("http://127.0.0.1:19902/base/sysutil/carTrackQueryByCarNo")));
        assertTrue(interceptor.beforeExecute(apiReq));
        assertEquals("/api/v1/internal/base/sysutil/carTrackQueryByCarNo", apiReq.url().getPath());
        assertEquals("forest-token-9", String.valueOf(apiReq.header("X-Internal-Token").getValue()));

        // 非 api 目标（同机不同端口，如 RoadPath 服务）：不改写也不带令牌
        ForestRequest<?> otherReq = new ForestRequest<>(configuration);
        otherReq.url(new com.dtflys.forest.http.ForestURL(
                new java.net.URL("http://127.0.0.1:18080/base/other")));
        interceptor.beforeExecute(otherReq);
        assertEquals("/base/other", otherReq.url().getPath());
        assertNull(otherReq.header("X-Internal-Token"));

        // 已是内部 API 路径：不重写但补令牌
        ForestRequest<?> v3Req = new ForestRequest<>(configuration);
        v3Req.url(new com.dtflys.forest.http.ForestURL(
                new java.net.URL("http://127.0.0.1:19902/api/v3/export/capabilities")));
        interceptor.beforeExecute(v3Req);
        assertEquals("/api/v3/export/capabilities", v3Req.url().getPath());
        assertEquals("forest-token-9", String.valueOf(v3Req.header("X-Internal-Token").getValue()));
    }

    private static void setField(Object target, String name, Object value) throws Exception
    {
        Field f = target.getClass().getDeclaredField(name);
        f.setAccessible(true);
        f.set(target, value);
    }
}
