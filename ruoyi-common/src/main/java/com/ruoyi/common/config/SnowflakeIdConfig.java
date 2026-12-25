package com.ruoyi.common.config;

import com.baomidou.mybatisplus.core.incrementer.IdentifierGenerator;
import com.ruoyi.common.id.SnowflakeIdGenerator;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.context.annotation.Bean;
import org.springframework.context.annotation.Configuration;

/**
 * 统一雪花主键配置：注册 MyBatis-Plus IdentifierGenerator，使 IdType.ASSIGN_ID
 * 使用 2024 epoch + 10 位 worker_id + 12 位序列的布局（与 API 侧一致）。
 *
 * <p>worker_id 通过 CAR_MONIT_SNOWFLAKE_WORKER_ID / app.snowflake.worker-id 配置，
 * 默认 1 以区分 API 侧 worker 0。</p>
 */
@Configuration
public class SnowflakeIdConfig {

    private static final Logger log = LoggerFactory.getLogger(SnowflakeIdConfig.class);

    @Bean
    public IdentifierGenerator identifierGenerator(
            @Value("${app.snowflake.worker-id:${CAR_MONIT_SNOWFLAKE_WORKER_ID:1}}") int workerId,
            @Value("${app.snowflake.max-backwards-ms:5}") int maxBackwardsMs) {
        final SnowflakeIdGenerator generator =
                new SnowflakeIdGenerator(workerId, SnowflakeIdGenerator.EPOCH_MS, maxBackwardsMs, null, 0L);
        log.info("snowflake ready (backend): worker_id={} epoch_ms={} max_backwards_ms={}",
                workerId, SnowflakeIdGenerator.EPOCH_MS, maxBackwardsMs);
        return new IdentifierGenerator() {
            @Override
            public Number nextId(Object entity) {
                return generator.nextId();
            }
        };
    }
}
