package com.ruoyi.web.controller.flow;

import com.ruoyi.flow.domain.FlowMessageInfo;
import org.junit.jupiter.api.Test;
import org.springframework.security.access.prepost.PreAuthorize;
import org.springframework.web.bind.annotation.DeleteMapping;
import org.springframework.web.bind.annotation.GetMapping;

import javax.servlet.http.HttpServletResponse;
import java.lang.reflect.Method;

import static org.junit.jupiter.api.Assertions.assertArrayEquals;
import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertNotNull;

/**
 * Verifies read/export endpoints use existing message permissions.
 */
class FlowMessageInfoControllerPermissionTest
{
    @Test
    void detailAndExportRequireExistingReadPermissions() throws Exception
    {
        assertPermission("getInfo", new Class<?>[] { String.class });
        assertPermission("export", new Class<?>[] { FlowMessageInfo.class });
        assertPermission("exportShrz", new Class<?>[] { FlowMessageInfo.class, HttpServletResponse.class });
    }

    @Test
    void destructiveMessageDeleteRequiresTheExistingManagementPermission() throws Exception
    {
        Method method = FlowMessageInfoController.class.getMethod("remove", String[].class);
        PreAuthorize authorization = method.getAnnotation(PreAuthorize.class);
        assertNotNull(authorization);
        assertEquals("@ss.hasPermi('flow:messageinfo:list')", authorization.value());

        DeleteMapping mapping = method.getAnnotation(DeleteMapping.class);
        assertNotNull(mapping);
        assertArrayEquals(new String[] { "/{ids}" }, mapping.value());
    }

    private static void assertPermission(String methodName, Class<?>[] parameters) throws Exception
    {
        Method method = FlowMessageInfoController.class.getMethod(methodName, parameters);
        PreAuthorize authorization = method.getAnnotation(PreAuthorize.class);
        assertNotNull(authorization, methodName + " must require a read permission");
        assertEquals(
                "@ss.hasPermi('flow:messageinfo:query') or @ss.hasPermi('flow:messageinfo:list')",
                authorization.value());
        assertNotNull(method.getAnnotation(GetMapping.class));
    }
}
