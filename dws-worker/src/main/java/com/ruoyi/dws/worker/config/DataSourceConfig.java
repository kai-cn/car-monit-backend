package com.ruoyi.dws.worker.config;

import com.zaxxer.hikari.HikariConfig;
import com.zaxxer.hikari.HikariDataSource;
import org.springframework.beans.factory.annotation.Qualifier;
import org.springframework.context.annotation.Bean;
import org.springframework.context.annotation.Configuration;
import org.springframework.context.annotation.Primary;
import org.springframework.jdbc.core.JdbcTemplate;
import org.springframework.jdbc.datasource.DataSourceTransactionManager;
import org.springframework.transaction.support.TransactionTemplate;

import javax.sql.DataSource;

/**
 * 两套数据源：源库 MySQL（只读）、目标库 GaussDB/PG（只写 DWS）。
 *
 * <p>刻意不用 {@code @Primary} 的自动装配：一旦有人在本模块里加了
 * {@code spring.datasource.*}，Spring Boot 会自动再建一个 DataSource，
 * 而 JdbcTemplate 注入会按类型歧义——那种错误在启动期就报，不会静默写错库，
 * 但排查成本高。这里显式命名，注入点一律带 {@code @Qualifier}。</p>
 */
@Configuration
public class DataSourceConfig {

    @Bean(name = "sourceDataSource", destroyMethod = "close")
    public HikariDataSource sourceDataSource(DwsWorkerProperties properties) {
        return build("dws-source", properties.getSource(), "com.mysql.cj.jdbc.Driver");
    }

    @Bean(name = "targetDataSource", destroyMethod = "close")
    @Primary
    public HikariDataSource targetDataSource(DwsWorkerProperties properties) {
        return build("dws-target", properties.getTarget(), "org.postgresql.Driver");
    }

    private HikariDataSource build(String poolName, DwsWorkerProperties.Endpoint endpoint, String driver) {
        HikariConfig config = new HikariConfig();
        config.setPoolName(poolName);
        config.setJdbcUrl(endpoint.getUrl());
        config.setUsername(endpoint.getUsername());
        config.setPassword(endpoint.getPassword());
        config.setDriverClassName(driver);
        config.setMaximumPoolSize(Math.max(1, endpoint.getMaximumPoolSize()));
        config.setMinimumIdle(1);
        config.setConnectionTimeout(5000L);
        config.setValidationTimeout(3000L);
        // 不在构造期连库：库暂时不可达时进程应该活着、让 /actuator/health 报 DOWN，
        // 而不是 CrashLoopBackOff——后者会让"到底是网络还是代码"这件事完全看不出来。
        config.setInitializationFailTimeout(-1L);
        return new HikariDataSource(config);
    }

    @Bean(name = "sourceJdbc")
    public JdbcTemplate sourceJdbc(@Qualifier("sourceDataSource") DataSource dataSource) {
        JdbcTemplate template = new JdbcTemplate(dataSource);
        template.setQueryTimeout(30);
        return template;
    }

    @Bean(name = "targetJdbc")
    public JdbcTemplate targetJdbc(@Qualifier("targetDataSource") DataSource dataSource) {
        JdbcTemplate template = new JdbcTemplate(dataSource);
        template.setQueryTimeout(60);
        return template;
    }

    @Bean(name = "targetTransactionTemplate")
    public TransactionTemplate targetTransactionTemplate(
            @Qualifier("targetDataSource") DataSource dataSource) {
        TransactionTemplate template = new TransactionTemplate(new DataSourceTransactionManager(dataSource));
        template.setTimeout(120);
        return template;
    }
}
