package com.ruoyi.web.controller.flow;

import com.ruoyi.flow.domain.FlowApplyInfo;
import org.junit.jupiter.api.Test;
import org.springframework.security.access.prepost.PreAuthorize;
import org.springframework.web.bind.annotation.GetMapping;

import java.lang.reflect.Method;

import static org.junit.jupiter.api.Assertions.assertArrayEquals;
import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertNotNull;

/**
 * Verifies the existing query permission is active on flow-application detail lookup.
 */
class FlowApplyInfoControllerPermissionTest
{
    @Test
    void detailRouteRequiresTheExistingQueryPermission() throws Exception
    {
        Method method = FlowApplyInfoController.class.getMethod("getInfo", String.class);

        PreAuthorize authorization = method.getAnnotation(PreAuthorize.class);
        assertNotNull(authorization);
        assertEquals("@ss.hasPermi('flow:applyinfo:query')", authorization.value());

        GetMapping mapping = method.getAnnotation(GetMapping.class);
        assertNotNull(mapping);
        assertArrayEquals(new String[] { "/{id}" }, mapping.value());
    }
}
