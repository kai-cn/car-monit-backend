package com.ruoyi.framework.aspectj;

import com.fasterxml.jackson.databind.JsonNode;
import com.fasterxml.jackson.databind.ObjectMapper;
import com.ruoyi.common.core.domain.entity.SysRole;
import com.ruoyi.common.core.domain.entity.SysUser;
import org.aspectj.lang.JoinPoint;
import org.junit.jupiter.api.Test;

import java.io.IOException;
import java.lang.reflect.Proxy;
import java.nio.file.Files;
import java.nio.file.Path;
import java.nio.file.Paths;
import java.util.ArrayList;
import java.util.Iterator;

import static org.junit.jupiter.api.Assertions.assertFalse;
import static org.junit.jupiter.api.Assertions.assertTrue;

/**
 * 直接读取语言无关 DataScope fixture，避免 Java/Python 各自维护一套预期值。
 */
class DataScopeBehaviorContractTest
{
    private final ObjectMapper objectMapper = new ObjectMapper();

    @Test
    void emptyRolesContractDeniesAll() throws Exception
    {
        JsonNode contract = loadContract();
        JsonNode testCase = findCase(contract, "empty-roles-deny-all");
        SysUser user = toUser(testCase.path("input").path("principal"));
        SysRole query = new SysRole();
        query.getParams().put(DataScopeAspect.DATA_SCOPE,
                testCase.path("input").path("requestParameters").path("dataScope").asText());

        DataScopeAspect.dataScopeFilter(joinPoint(query), user, "d", "u");

        assertTrue("deny_all".equals(testCase.path("expected").path("decision").asText()));
        assertTrue(query.getParams().get(DataScopeAspect.DATA_SCOPE).toString().contains("1=0"));
        assertFalse(query.getParams().get(DataScopeAspect.DATA_SCOPE).toString().contains("1=1"));
    }

    @Test
    void allGrantContractRemovesRequestPredicate() throws Exception
    {
        JsonNode contract = loadContract();
        JsonNode testCase = findCase(contract, "all-grant-clears-stale-predicate");
        SysUser user = toUser(testCase.path("input").path("principal"));
        SysRole query = new SysRole();
        query.getParams().put(DataScopeAspect.DATA_SCOPE,
                testCase.path("input").path("requestParameters").path("dataScope").asText());

        DataScopeAspect.dataScopeFilter(joinPoint(query), user, "d", "u");

        assertTrue("unrestricted".equals(testCase.path("expected").path("decision").asText()));
        assertFalse(query.getParams().containsKey(DataScopeAspect.DATA_SCOPE));
    }

    @Test
    void departmentScopeContractMatchesPredicateSemantics() throws Exception
    {
        JsonNode contract = loadContract();
        JsonNode testCase = findCase(contract, "department-scope");
        SysUser user = toUser(testCase.path("input").path("principal"));
        SysRole query = new SysRole();

        DataScopeAspect.dataScopeFilter(joinPoint(query), user, "d", "u");

        JsonNode predicate = testCase.path("expected").path("predicate");
        assertTrue("filtered".equals(testCase.path("expected").path("decision").asText()));
        assertTrue(query.getParams().get(DataScopeAspect.DATA_SCOPE).toString()
                .contains("d.dept_id = " + predicate.path("value").asText()));
    }

    private JsonNode loadContract() throws IOException
    {
        Path current = Paths.get("").toAbsolutePath();
        while (current != null)
        {
            Path candidate = current.resolve("docs/behavior-contracts/security/datascope.v1.json");
            if (Files.isRegularFile(candidate))
            {
                return objectMapper.readTree(candidate.toFile());
            }
            current = current.getParent();
        }
        throw new IllegalStateException("Cannot locate docs/behavior-contracts/security/datascope.v1.json");
    }

    private static JsonNode findCase(JsonNode contract, String id)
    {
        for (JsonNode testCase : contract.path("cases"))
        {
            if (id.equals(testCase.path("id").asText()))
            {
                return testCase;
            }
        }
        throw new IllegalArgumentException("Missing DataScope contract case: " + id);
    }

    private static SysUser toUser(JsonNode principal)
    {
        SysUser user = new SysUser();
        user.setUserId(principal.path("userId").isNumber() ? principal.path("userId").asLong() : null);
        user.setDeptId(principal.path("departmentId").isNumber() ? principal.path("departmentId").asLong() : null);
        user.setAdmin(principal.path("administrator").asBoolean(false));
        ArrayList<SysRole> roles = new ArrayList<>();
        Iterator<JsonNode> iterator = principal.path("roles").elements();
        while (iterator.hasNext())
        {
            JsonNode roleNode = iterator.next();
            SysRole role = new SysRole();
            role.setRoleId(roleNode.path("roleId").isNumber() ? roleNode.path("roleId").asLong() : null);
            role.setDataScope(toJavaScope(roleNode.path("scope").asText()));
            roles.add(role);
        }
        user.setRoles(roles);
        return user;
    }

    private static String toJavaScope(String scope)
    {
        switch (scope)
        {
            case "ALL":
                return DataScopeAspect.DATA_SCOPE_ALL;
            case "CUSTOM":
                return DataScopeAspect.DATA_SCOPE_CUSTOM;
            case "DEPT":
                return DataScopeAspect.DATA_SCOPE_DEPT;
            case "DEPT_AND_CHILD":
                return DataScopeAspect.DATA_SCOPE_DEPT_AND_CHILD;
            case "SELF":
                return DataScopeAspect.DATA_SCOPE_SELF;
            default:
                return scope;
        }
    }

    private static JoinPoint joinPoint(Object entity)
    {
        return (JoinPoint) Proxy.newProxyInstance(
                JoinPoint.class.getClassLoader(),
                new Class<?>[] { JoinPoint.class },
                (proxy, method, args) -> "getArgs".equals(method.getName())
                        ? new Object[] { entity }
                        : null);
    }
}
