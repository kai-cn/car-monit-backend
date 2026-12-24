package com.ruoyi.integration.api;

import com.dtflys.forest.http.ForestRequest;
import com.dtflys.forest.http.ForestURL;
import com.dtflys.forest.interceptor.Interceptor;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.stereotype.Component;

/**
 * Forest 调用 api 时的统一机器鉴权拦截器。
 *
 * <p>backend 内的 {@code HttpSysUtilApiService}、{@code HttpBaseInfoApiService}、
 * {@code HttpOdsRtSzdnSnapshotFlowAddcodeService} 等 Forest 客户端原本不带任何凭证直连
 * {@code /base/**}。本拦截器只针对 {@code vehicleMonitor.baseUrl} 对应的主机与端口：</p>
 * <ul>
 *   <li>注入 {@code X-Internal-Token}；</li>
 *   <li>把 {@code /base/**}、{@code /manager/fwqclls/**} 重写为 {@code /api/v1/internal/**}。</li>
 * </ul>
 * 非 api 目标（如路网路径服务、恒达接口）不改写也不附带内部令牌，防止凭证外泄。
 */
@Component
public class TrafficApiForestInterceptor implements Interceptor<Object>
{
    @Value("${vehicleMonitor.baseUrl}")
    private String baseUrl;

    @Value("${traffic-api.internal-token:}")
    private String internalToken;

    public TrafficApiForestInterceptor()
    {
    }

    @Autowired
    public TrafficApiForestInterceptor(@Value("${vehicleMonitor.baseUrl}") String baseUrl,
                                       @Value("${traffic-api.internal-token:}") String internalToken)
    {
        this.baseUrl = baseUrl;
        this.internalToken = internalToken;
    }

    @Override
    public boolean beforeExecute(ForestRequest request)
    {
        ForestURL url = request.url();
        if (url != null && TrafficApiInternalEndpoint.isApiTarget(baseUrl, url.getHost(), url.getPort()))
        {
            String mapped = TrafficApiInternalEndpoint.toInternalPath(url.getPath());
            if (!mapped.equals(url.getPath()))
            {
                url.setPath(mapped);
            }
            if (internalToken != null && !internalToken.trim().isEmpty()
                    && request.header(TrafficApiInternalEndpoint.TOKEN_HEADER) == null)
            {
                request.addHeader(TrafficApiInternalEndpoint.TOKEN_HEADER, internalToken.trim());
            }
        }
        return true;
    }
}
