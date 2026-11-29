package com.ruoyi.web.controller.system;

import com.ruoyi.common.core.domain.entity.SysRole;
import org.junit.jupiter.api.Test;
import org.springframework.security.access.prepost.PreAuthorize;
import org.springframework.web.bind.annotation.GetMapping;

import java.lang.reflect.Method;

import static org.junit.jupiter.api.Assertions.assertArrayEquals;
import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertNotNull;

/**
 * 角色列表 Controller 细粒度授权回归测试。
 */
class SysRoleControllerPermissionTest
{
    @Test
    void roleListRequiresTheSeededRoleListPermission() throws Exception
    {
        Method method = SysRoleController.class.getMethod("list", SysRole.class);

        PreAuthorize authorization = method.getAnnotation(PreAuthorize.class);
        assertNotNull(authorization, "role list must not rely on authentication alone");
        assertEquals("@ss.hasPermi('system:role:list')", authorization.value());

        GetMapping mapping = method.getAnnotation(GetMapping.class);
        assertNotNull(mapping);
        assertArrayEquals(new String[] { "/list" }, mapping.value());
    }
}
