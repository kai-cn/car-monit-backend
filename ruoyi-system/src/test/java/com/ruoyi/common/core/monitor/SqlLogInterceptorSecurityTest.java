package com.ruoyi.common.core.monitor;

import org.junit.jupiter.api.Test;

import java.lang.reflect.Field;
import java.util.Properties;

import static org.junit.jupiter.api.Assertions.assertFalse;
import static org.junit.jupiter.api.Assertions.assertTrue;

/**
 * SQL 日志默认不输出绑定参数值，只有显式配置时才启用完整 SQL。
 */
class SqlLogInterceptorSecurityTest
{
    @Test
    void fullSqlParameterLoggingIsDisabledByDefault() throws Exception
    {
        SqlLogInterceptor interceptor = new SqlLogInterceptor();
        Field field = SqlLogInterceptor.class.getDeclaredField("printFullSql");
        field.setAccessible(true);

        assertFalse(field.getBoolean(interceptor));
    }

    @Test
    void fullSqlLoggingCanOnlyBeEnabledByExplicitConfiguration() throws Exception
    {
        SqlLogInterceptor interceptor = new SqlLogInterceptor();
        Properties properties = new Properties();
        properties.setProperty("printFullSql", "true");
        interceptor.setProperties(properties);

        Field field = SqlLogInterceptor.class.getDeclaredField("printFullSql");
        field.setAccessible(true);
        assertTrue(field.getBoolean(interceptor));
    }
}
