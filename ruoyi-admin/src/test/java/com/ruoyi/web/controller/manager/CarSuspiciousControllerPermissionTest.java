package com.ruoyi.web.controller.manager;

import com.ruoyi.manager.domain.CarSuspicious;
import org.junit.jupiter.api.Test;
import org.springframework.security.access.prepost.PreAuthorize;
import org.springframework.web.bind.annotation.PutMapping;

import java.lang.reflect.Method;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertNotNull;

/**
 * 可疑车辆人工核验入口权限回归测试。
 */
class CarSuspiciousControllerPermissionTest
{
    @Test
    void manualCheckRequiresExistingEditPermission() throws Exception
    {
        Method method = CarSuspiciousController.class.getMethod("check", CarSuspicious.class);

        PreAuthorize authorization = method.getAnnotation(PreAuthorize.class);
        assertNotNull(authorization);
        assertEquals("@ss.hasPermi('manager:suspicious:edit')", authorization.value());

        PutMapping mapping = method.getAnnotation(PutMapping.class);
        assertNotNull(mapping);
        assertEquals("/check", mapping.value()[0]);
    }
}
