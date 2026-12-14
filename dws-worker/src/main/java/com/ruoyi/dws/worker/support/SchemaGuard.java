package com.ruoyi.dws.worker.support;

import java.util.regex.Pattern;

/**
 * schema 名会被拼进 SQL（{@code DELETE FROM jl_data01.dws_escape_daily}），
 * 而 JDBC 不能给标识符用占位符。所以只接受"合法标识符"这一种形态，
 * 其余一律在启动期抛错——宁可起不来，也不要拼出一句能执行的怪 SQL。
 */
public final class SchemaGuard {

    private static final Pattern IDENTIFIER = Pattern.compile("[A-Za-z_][A-Za-z0-9_]{0,62}");

    private SchemaGuard() {
    }

    public static String require(String schema) {
        if (schema == null || !IDENTIFIER.matcher(schema).matches()) {
            throw new IllegalArgumentException(
                    "非法的 schema 名: " + schema + "（只允许字母/数字/下划线，且不以数字开头）");
        }
        return schema;
    }
}
