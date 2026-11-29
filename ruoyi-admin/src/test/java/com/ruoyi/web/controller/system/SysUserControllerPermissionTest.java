package com.ruoyi.web.controller.system;

import com.ruoyi.common.core.domain.entity.SysUser;
import org.junit.jupiter.api.Test;
import org.springframework.security.access.prepost.PreAuthorize;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.PutMapping;

import static org.junit.jupiter.api.Assertions.assertArrayEquals;
import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertNotNull;

/**
 * 用户列表与证书绑定入口的功能权限回归测试。
 */
class SysUserControllerPermissionTest
{
    @Test
    void userManagementListRequiresTheExistingListPermission() throws Exception
    {
        java.lang.reflect.Method method = SysUserController.class.getMethod("list", SysUser.class);

        PreAuthorize authorization = method.getAnnotation(PreAuthorize.class);
        assertNotNull(authorization);
        assertEquals("@ss.hasPermi('system:user:list')", authorization.value());

        GetMapping mapping = method.getAnnotation(GetMapping.class);
        assertNotNull(mapping);
        assertArrayEquals(new String[] { "/list" }, mapping.value());
    }

    @Test
    void certificateBindingRequiresTheExistingDedicatedPermission() throws Exception
    {
        java.lang.reflect.Method method = SysUserController.class.getMethod("bindUky", SysUser.class);

        PreAuthorize authorization = method.getAnnotation(PreAuthorize.class);
        assertNotNull(authorization);
        assertEquals("@ss.hasPermi('system:user:bind')", authorization.value());

        PutMapping mapping = method.getAnnotation(PutMapping.class);
        assertNotNull(mapping);
        assertArrayEquals(new String[] { "/bindUky" }, mapping.value());
    }
}
