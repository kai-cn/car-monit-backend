package com.ruoyi.framework.aspectj;

import com.ruoyi.common.core.domain.BaseEntity;
import com.ruoyi.common.core.domain.entity.SysDept;
import com.ruoyi.common.core.domain.entity.SysRole;
import com.ruoyi.common.core.domain.entity.SysUser;
import org.apache.ibatis.mapping.BoundSql;
import org.apache.ibatis.session.Configuration;
import org.apache.ibatis.builder.xml.XMLMapperBuilder;
import org.apache.ibatis.io.Resources;
import org.aspectj.lang.JoinPoint;
import org.junit.jupiter.api.Test;

import java.io.InputStream;
import java.lang.reflect.Proxy;
import java.util.ArrayList;
import java.util.Arrays;

import static org.junit.jupiter.api.Assertions.assertFalse;
import static org.junit.jupiter.api.Assertions.assertNotNull;
import static org.junit.jupiter.api.Assertions.assertTrue;

/**
 * DataScope 权限片段生成、用户/部门/角色 Mapper SQL 生效情况与原样插值信任边界回归测试。
 */
class DataScopeAspectSecurityTest
{
    private static final String ATTACKER_SQL = " OR 1=1 --";

    @Test
    void departmentScopeReplacesCallerSuppliedSqlFragment()
    {
        SysRole role = role(10L, DataScopeAspect.DATA_SCOPE_DEPT);
        SysUser user = user(100L, 20L, role);
        SysRole query = queryWithUntrustedScope();
        JoinPoint point = joinPoint(query);

        DataScopeAspect.dataScopeFilter(point, user, "d", "u");

        String scope = query.getParams().get(DataScopeAspect.DATA_SCOPE).toString();
        assertTrue(scope.contains("d.dept_id = 20"));
        assertFalse(scope.contains(ATTACKER_SQL));
    }

    @Test
    void allDataScopeRemovesCallerSuppliedSqlFragment()
    {
        SysUser user = user(100L, 20L, role(1L, DataScopeAspect.DATA_SCOPE_ALL));
        SysRole query = queryWithUntrustedScope();

        DataScopeAspect.dataScopeFilter(joinPoint(query), user, "d", "u");

        assertFalse(query.getParams().containsKey(DataScopeAspect.DATA_SCOPE));
    }

    @Test
    void emptyRoleSetFailsClosedInsteadOfRemovingOnlyFilter()
    {
        SysUser user = user(100L, 20L);
        SysRole query = queryWithUntrustedScope();

        DataScopeAspect.dataScopeFilter(joinPoint(query), user, "d", "u");

        String scope = query.getParams().get(DataScopeAspect.DATA_SCOPE).toString();
        assertTrue(scope.contains("1=0"));
        assertFalse(scope.contains(ATTACKER_SQL));
    }

    @Test
    void nullRoleCollectionFailsClosed()
    {
        SysUser user = user(100L, 20L);
        user.setRoles(null);
        SysRole query = queryWithUntrustedScope();

        DataScopeAspect.dataScopeFilter(joinPoint(query), user, "d", "u");

        assertTrue(query.getParams().get(DataScopeAspect.DATA_SCOPE).toString().contains("1=0"));
    }

    @Test
    void unknownRoleScopeFailsClosed()
    {
        SysUser user = user(100L, 20L, role(30L, "unknown"));
        SysRole query = queryWithUntrustedScope();

        DataScopeAspect.dataScopeFilter(joinPoint(query), user, "d", "u");

        String scope = query.getParams().get(DataScopeAspect.DATA_SCOPE).toString();
        assertTrue(scope.contains("1=0"));
        assertFalse(scope.contains(ATTACKER_SQL));
    }

    @Test
    void nullUserFailsClosed()
    {
        SysRole query = queryWithUntrustedScope();

        DataScopeAspect.dataScopeFilter(joinPoint(query), null, "d", "u");

        assertTrue(query.getParams().get(DataScopeAspect.DATA_SCOPE).toString().contains("1=0"));
    }

    @Test
    void customDepartmentScopeUsesNumericRoleId()
    {
        SysUser user = user(100L, 20L, role(30L, DataScopeAspect.DATA_SCOPE_CUSTOM));
        SysRole query = queryWithUntrustedScope();

        DataScopeAspect.dataScopeFilter(joinPoint(query), user, "d", "u");

        String scope = query.getParams().get(DataScopeAspect.DATA_SCOPE).toString();
        assertTrue(scope.contains("d.dept_id IN"));
        assertTrue(scope.contains("role_id = 30"));
        assertFalse(scope.contains(ATTACKER_SQL));
    }

    @Test
    void selfScopeWithoutUserAliasGeneratesDenyAllPredicate()
    {
        SysUser user = user(100L, 20L, role(5L, DataScopeAspect.DATA_SCOPE_SELF));
        SysRole query = queryWithUntrustedScope();

        DataScopeAspect.dataScopeFilter(joinPoint(query), user, "d", "");

        String scope = query.getParams().get(DataScopeAspect.DATA_SCOPE).toString();
        assertTrue(scope.contains("1=0"));
        assertFalse(scope.contains(ATTACKER_SQL));
    }

    @Test
    void multipleRolesAreCombinedAsAnOrUnion()
    {
        SysUser user = user(100L, 20L,
                role(10L, DataScopeAspect.DATA_SCOPE_DEPT),
                role(11L, DataScopeAspect.DATA_SCOPE_SELF));
        SysRole query = new SysRole();

        DataScopeAspect.dataScopeFilter(joinPoint(query), user, "d", "u");

        String scope = query.getParams().get(DataScopeAspect.DATA_SCOPE).toString();
        assertTrue(scope.contains("d.dept_id = 20"));
        assertTrue(scope.contains("u.user_id = 100"));
        assertTrue(scope.contains(" OR "));
    }

    @Test
    void mapperBoundSqlDoesNotRetainUntrustedFragmentAfterScopeEvaluation() throws Exception
    {
        Configuration configuration = mapperConfiguration();
        SysRole query = queryWithUntrustedScope();
        SysUser adminScope = user(100L, 20L, role(1L, DataScopeAspect.DATA_SCOPE_ALL));

        // 先证明 Mapper 确实把 params.dataScope 原样拼接进 SQL。
        BoundSql before = configuration
                .getMappedStatement("com.ruoyi.system.mapper.SysRoleMapper.selectRoleList")
                .getBoundSql(query);
        assertTrue(before.getSql().contains(ATTACKER_SQL));

        // 全部数据权限路径必须先清除请求预置值，不生成任何 SQL 过滤片段。
        DataScopeAspect.dataScopeFilter(joinPoint(query), adminScope, "d", "");
        BoundSql after = configuration
                .getMappedStatement("com.ruoyi.system.mapper.SysRoleMapper.selectRoleList")
                .getBoundSql(query);

        assertFalse(after.getSql().contains(ATTACKER_SQL));
        assertNotNull(after.getSql());
    }

    @Test
    void userDepartmentAndRoleMapperQueriesApplyGeneratedScope() throws Exception
    {
        Configuration configuration = mapperConfiguration();

        SysUser user = new SysUser();
        user.getParams().put(DataScopeAspect.DATA_SCOPE, " AND (d.dept_id = 20 AND u.user_id = 100)");
        String userSql = configuration
                .getMappedStatement("com.ruoyi.system.mapper.SysUserMapper.selectUserList")
                .getBoundSql(user).getSql();
        assertTrue(userSql.contains("d.dept_id = 20"));
        assertTrue(userSql.contains("u.user_id = 100"));

        SysDept dept = new SysDept();
        dept.getParams().put(DataScopeAspect.DATA_SCOPE, " AND (d.dept_id = 20)");
        String deptSql = configuration
                .getMappedStatement("com.ruoyi.system.mapper.SysDeptMapper.selectDeptList")
                .getBoundSql(dept).getSql();
        assertTrue(deptSql.contains("d.dept_id = 20"));

        SysRole role = new SysRole();
        role.getParams().put(DataScopeAspect.DATA_SCOPE, " AND (d.dept_id = 20)");
        String roleSql = configuration
                .getMappedStatement("com.ruoyi.system.mapper.SysRoleMapper.selectRoleList")
                .getBoundSql(role).getSql();
        assertTrue(roleSql.contains("d.dept_id = 20"));
    }

    @Test
    void dataScopeCleanupHandlesMissingOrNonEntityArguments()
    {
        JoinPoint noArgs = joinPoint();
        DataScopeAspect.clearDataScopeParameter(noArgs);
        DataScopeAspect.dataScopeFilter(noArgs,
                user(100L, 20L, role(10L, DataScopeAspect.DATA_SCOPE_DEPT)), "d", "u");

        JoinPoint nonEntity = joinPoint(new Object());
        DataScopeAspect.clearDataScopeParameter(nonEntity);
        DataScopeAspect.dataScopeFilter(nonEntity,
                user(100L, 20L, role(10L, DataScopeAspect.DATA_SCOPE_DEPT)), "d", "u");
    }

    private static Configuration mapperConfiguration() throws Exception
    {
        Configuration configuration = new Configuration();
        configuration.getTypeAliasRegistry().registerAlias("SysRole", SysRole.class);
        configuration.getTypeAliasRegistry().registerAlias("SysUser", SysUser.class);
        configuration.getTypeAliasRegistry().registerAlias("SysDept", SysDept.class);
        String[] resources = {
                "mapper/system/SysRoleMapper.xml",
                "mapper/system/SysUserMapper.xml",
                "mapper/system/SysDeptMapper.xml"
        };
        for (String resource : resources)
        {
            try (InputStream input = Resources.getResourceAsStream(resource))
            {
                new XMLMapperBuilder(input, configuration, resource, configuration.getSqlFragments()).parse();
            }
        }
        return configuration;
    }

    private static SysRole queryWithUntrustedScope()
    {
        SysRole query = new SysRole();
        query.getParams().put(DataScopeAspect.DATA_SCOPE, ATTACKER_SQL);
        return query;
    }

    private static SysRole role(Long roleId, String scope)
    {
        SysRole role = new SysRole();
        role.setRoleId(roleId);
        role.setDataScope(scope);
        return role;
    }

    private static SysUser user(Long userId, Long deptId, SysRole... roles)
    {
        SysUser user = new SysUser();
        user.setUserId(userId);
        user.setDeptId(deptId);
        user.setRoles(new ArrayList<SysRole>(Arrays.asList(roles)));
        return user;
    }

    private static JoinPoint joinPoint(Object... args)
    {
        return (JoinPoint) Proxy.newProxyInstance(
                JoinPoint.class.getClassLoader(),
                new Class<?>[] { JoinPoint.class },
                (proxy, method, methodArgs) -> {
                    if ("getArgs".equals(method.getName()))
                    {
                        return args;
                    }
                    if ("toString".equals(method.getName()))
                    {
                        return "DataScope test JoinPoint";
                    }
                    return null;
                });
    }
}
