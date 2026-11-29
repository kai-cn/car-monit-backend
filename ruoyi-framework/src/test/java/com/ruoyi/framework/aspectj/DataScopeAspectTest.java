package com.ruoyi.framework.aspectj;

import com.ruoyi.common.core.domain.entity.SysRole;
import com.ruoyi.common.core.domain.entity.SysUser;
import org.apache.ibatis.builder.xml.XMLMapperBuilder;
import org.apache.ibatis.mapping.BoundSql;
import org.apache.ibatis.session.Configuration;
import org.aspectj.lang.JoinPoint;
import org.junit.jupiter.api.Test;
import org.springframework.validation.DataBinder;
import org.springframework.beans.MutablePropertyValues;

import java.io.InputStream;
import java.lang.reflect.Proxy;
import java.util.Arrays;
import java.util.HashMap;
import java.util.Map;

import static org.junit.jupiter.api.Assertions.assertDoesNotThrow;
import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertFalse;
import static org.junit.jupiter.api.Assertions.assertNotNull;
import static org.junit.jupiter.api.Assertions.assertTrue;

/**
 * 验证 DataScope 请求参数不能以原样 SQL 片段进入 Mapper。
 *
 * <p>测试使用真实 SysRoleMapper.xml 构造 BoundSql，不连接数据库。</p>
 */
class DataScopeAspectTest
{
    private static final String INJECTED_SQL = " OR 1=1 --";

    @Test
    void requestBoundSqlFragmentIsRemovedBeforeMapperSqlIsBuilt() throws Exception
    {
        SysRole role = bindDataScope(INJECTED_SQL);
        assertEquals(INJECTED_SQL, role.getParams().get(DataScopeAspect.DATA_SCOPE));

        DataScopeAspect.clearClientSuppliedDataScope(new Object[] { role });

        BoundSql boundSql = buildRoleListSql(role);
        assertFalse(boundSql.getSql().contains("OR 1=1"));
        assertFalse(role.getParams().containsKey(DataScopeAspect.DATA_SCOPE));
    }

    @Test
    void generatedDepartmentScopeReplacesRequestBoundSqlFragment() throws Exception
    {
        SysRole query = bindDataScope(INJECTED_SQL);
        query.getParams().put("beginTime", "2026-01-01");

        DataScopeAspect.clearClientSuppliedDataScope(new Object[] { query });

        SysRole departmentRole = new SysRole();
        departmentRole.setDataScope(DataScopeAspect.DATA_SCOPE_DEPT);

        SysUser user = new SysUser(2L);
        user.setDeptId(42L);
        user.setRoles(Arrays.asList(departmentRole));

        DataScopeAspect.dataScopeFilter(joinPoint(query), user, "d", "");

        String generatedScope = String.valueOf(query.getParams().get(DataScopeAspect.DATA_SCOPE));
        assertTrue(generatedScope.contains("d.dept_id = 42"));
        assertFalse(generatedScope.contains("OR 1=1"));

        BoundSql boundSql = buildRoleListSql(query);
        assertTrue(boundSql.getSql().contains("d.dept_id = 42"));
        assertFalse(boundSql.getSql().contains("OR 1=1"));
        assertTrue(boundSql.getSql().contains("date_format"));
        assertEquals("2026-01-01", query.getParams().get("beginTime"));
    }

    @Test
    void allDataRoleDoesNotPreserveRequestSuppliedSqlFragment() throws Exception
    {
        SysRole query = bindDataScope(INJECTED_SQL);
        DataScopeAspect.clearClientSuppliedDataScope(new Object[] { query });

        SysRole allDataRole = new SysRole();
        allDataRole.setDataScope(DataScopeAspect.DATA_SCOPE_ALL);

        SysUser user = new SysUser(2L);
        user.setRoles(Arrays.asList(allDataRole));

        DataScopeAspect.dataScopeFilter(joinPoint(query), user, "d", "");

        assertFalse(query.getParams().containsKey(DataScopeAspect.DATA_SCOPE));
        assertFalse(buildRoleListSql(query).getSql().contains("OR 1=1"));
    }

    @Test
    void clearGuardHandlesMissingOrNonEntityArguments()
    {
        assertDoesNotThrow(() -> DataScopeAspect.clearClientSuppliedDataScope(null));
        assertDoesNotThrow(() -> DataScopeAspect.clearClientSuppliedDataScope(new Object[0]));
        assertDoesNotThrow(() -> DataScopeAspect.clearClientSuppliedDataScope(new Object[] { "not-an-entity" }));

        SysRole query = new SysRole();
        query.getParams().put("beginTime", "2026-01-01");
        assertDoesNotThrow(() -> DataScopeAspect.clearClientSuppliedDataScope(new Object[] { query }));
        assertEquals("2026-01-01", query.getParams().get("beginTime"));
    }

    private SysRole bindDataScope(String value)
    {
        SysRole role = new SysRole();
        Map<String, Object> values = new HashMap<String, Object>();
        values.put("params[dataScope]", value);

        DataBinder binder = new DataBinder(role);
        binder.bind(new MutablePropertyValues(values));
        return role;
    }

    private BoundSql buildRoleListSql(SysRole role) throws Exception
    {
        Configuration configuration = new Configuration();
        configuration.getTypeAliasRegistry().registerAlias("SysRole", SysRole.class);

        InputStream mapperXml = getClass().getClassLoader()
                .getResourceAsStream("mapper/system/SysRoleMapper.xml");
        assertNotNull(mapperXml, "SysRoleMapper.xml must be available on the test classpath");
        try (InputStream input = mapperXml)
        {
            XMLMapperBuilder parser = new XMLMapperBuilder(input, configuration,
                    "mapper/system/SysRoleMapper.xml", configuration.getSqlFragments());
            parser.parse();
        }

        return configuration.getMappedStatement(
                "com.ruoyi.system.mapper.SysRoleMapper.selectRoleList").getBoundSql(role);
    }

    private JoinPoint joinPoint(final SysRole role)
    {
        return (JoinPoint) Proxy.newProxyInstance(
                JoinPoint.class.getClassLoader(),
                new Class<?>[] { JoinPoint.class },
                (proxy, method, args) -> {
                    if ("getArgs".equals(method.getName()))
                    {
                        return new Object[] { role };
                    }
                    if ("toString".equals(method.getName()))
                    {
                        return "DataScopeAspectTestJoinPoint";
                    }
                    return null;
                });
    }
}
