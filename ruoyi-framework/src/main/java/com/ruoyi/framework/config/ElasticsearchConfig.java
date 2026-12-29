package com.ruoyi.framework.config;

import co.elastic.clients.elasticsearch.ElasticsearchClient;
import co.elastic.clients.json.jackson.JacksonJsonpMapper;
import co.elastic.clients.transport.rest_client.RestClientTransport;
import org.apache.http.HttpHost;
import org.elasticsearch.client.RestClient;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.context.annotation.Bean;
import org.springframework.context.annotation.Configuration;

/**
 * Elasticsearch 9.x 客户端配置（官方 Java API Client + 同版本低层 RestClient）。
 *
 * <p>与 car-monit-api 保持一致的 ES 9.5.7 客户端栈：低层 {@link RestClient} 负责连接与生命周期，
 * {@link ElasticsearchClient} 提供类型化查询/写入 API；Bean 销毁时自动关闭底层连接。</p>
 *
 * @author ruoyi
 */
@Configuration
public class ElasticsearchConfig {

    /** Elasticsearch服务器主机地址 */
    @Value("${elasticsearch.host}")
    private String host;

    /** Elasticsearch服务端口，默认9200 */
    @Value("${elasticsearch.port}")
    private int port;

    /**
     * 创建 ES 9.x 低层 RestClient（Spring 负责 destroyMethod=close）。
     */
    @Bean(destroyMethod = "close")
    public RestClient restClient() {
        return RestClient.builder(new HttpHost(host, port, "http")).build();
    }

    /**
     * 创建 ES 9.x 类型化 ElasticsearchClient，复用低层 RestClient 与 Jackson 2 JSON 映射器。
     */
    @Bean
    public ElasticsearchClient elasticsearchClient(RestClient restClient) {
        RestClientTransport transport = new RestClientTransport(restClient, new JacksonJsonpMapper());
        return new ElasticsearchClient(transport);
    }
}
