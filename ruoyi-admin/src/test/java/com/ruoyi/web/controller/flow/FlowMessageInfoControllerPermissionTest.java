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
import static org.junit.jupiter.api.Assertions.assertEquals;

/**
 * Verifies message read/export and destructive routes have explicit existing permission checks.
 */
class FlowMessageInfoControllerPermissionTest
{
    private static final String READ_PERMISSION =
            "@ss.hasPermi('flow:messageinfo:query') or @ss.hasPermi('flow:messageinfo:list')";

    @Test
    void detailAndExportRequireExistingReadPermissions() throws Exception
    {
        assertReadPermission("getInfo", new Class<?>[] { String.class });
        assertReadPermission("export", new Class<?>[] { FlowMessageInfo.class });
        assertReadPermission("exportShrz", new Class<?>[] { FlowMessageInfo.class, HttpServletResponse.class });
    }

    @Test
    void personalMessageViewsRequireExistingQueryOrListPermission() throws Exception
    {
        assertReadPermission("list", new Class<?>[] { FlowMessageInfo.class });
        assertReadPermission("listyb", new Class<?>[] { FlowMessageInfo.class });
        assertReadPermission("listyj", new Class<?>[] { FlowMessageInfo.class });
        assertReadPermission("listxx", new Class<?>[] { FlowMessageInfo.class });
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

    @Test
    void exportScopeRejectsUnknownFlagsAndAlwaysOverridesCallerUserId()
    {
        FlowMessageInfo query = new FlowMessageInfo();
        query.setFlag("unrestricted");
        query.setUserId(999L);

        FlowMessageInfoController.enforceExportScope(query, 100L);

        assertEquals("myxx", query.getFlag());
        assertEquals(100L, query.getUserId());
    }

    @Test
    void exportScopePreservesOnlyKnownRecipientViewFlags()
    {
        FlowMessageInfo query = new FlowMessageInfo();
        query.setFlag("myyb");
        query.setUserId(999L);

        FlowMessageInfoController.enforceExportScope(query, 100L);

        assertEquals("myyb", query.getFlag());
        assertEquals(100L, query.getUserId());
    }

    private static void assertReadPermission(String methodName, Class<?>[] parameters) throws Exception
    {
        Method method = FlowMessageInfoController.class.getMethod(methodName, parameters);
        PreAuthorize authorization = method.getAnnotation(PreAuthorize.class);
        assertNotNull(authorization, methodName + " must require a read permission");
        assertEquals(READ_PERMISSION, authorization.value());
        assertNotNull(method.getAnnotation(GetMapping.class));
    }
}
