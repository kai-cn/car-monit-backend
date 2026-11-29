package com.ruoyi.web.controller.flow;

import com.ruoyi.flow.domain.FlowMessageDispose;
import org.junit.jupiter.api.Test;
import org.springframework.security.access.prepost.PreAuthorize;
import org.springframework.web.bind.annotation.DeleteMapping;
import org.springframework.web.bind.annotation.GetMapping;

import java.lang.reflect.Method;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertNotNull;

/**
 * Verifies disposition read/manage endpoints have explicit permissions and scope filters.
 */
class FlowMessageDisposeControllerPermissionTest
{
    private static final String READ =
            "@ss.hasPermi('flow:messageinfo:query') or @ss.hasPermi('flow:messageinfo:list')";

    @Test
    void detailListAndExportRequireExistingMessageReadPermissions() throws Exception
    {
        assertPermission("getInfo", new Class<?>[] { String.class }, READ);
        assertPermission("list", new Class<?>[] { FlowMessageDispose.class }, READ);
        assertPermission("export", new Class<?>[] { FlowMessageDispose.class }, READ);
    }

    @Test
    void assigningOrChangingRecipientsRequiresGlobalMessageListPermission() throws Exception
    {
        assertPermission("add", new Class<?>[] { FlowMessageDispose.class },
                "@ss.hasPermi('flow:messageinfo:list')");
        assertPermission("edit", new Class<?>[] { FlowMessageDispose.class },
                "@ss.hasPermi('flow:messageinfo:list')");
    }

    @Test
    void genericBatchDeleteRequiresGlobalMessageListPermission() throws Exception
    {
        assertPermission("remove", new Class<?>[] { String[].class },
                "@ss.hasPermi('flow:messageinfo:list')");
    }

    @Test
    void selfServiceMutationsRequireMessageReadPermission() throws Exception
    {
        assertPermission("removeFlowMessage", new Class<?>[] { String.class }, READ);
        assertPermission("szzdFlowMessage", new Class<?>[] { String.class }, READ);
    }

    @Test
    void detailRouteUsesPathId() throws Exception
    {
        Method method = FlowMessageDisposeController.class.getMethod("getInfo", String.class);
        GetMapping mapping = method.getAnnotation(GetMapping.class);
        assertNotNull(mapping);
        assertEquals("/{id}", mapping.value()[0]);
    }

    @Test
    void genericBatchDeleteUsesIdsRoute() throws Exception
    {
        Method method = FlowMessageDisposeController.class.getMethod("remove", String[].class);
        DeleteMapping mapping = method.getAnnotation(DeleteMapping.class);
        assertNotNull(mapping);
        assertEquals("/{ids}", mapping.value()[0]);
    }

    @Test
    void recipientScopeAlwaysEnforcesActiveRowsAndOverridesCallerBussId()
    {
        FlowMessageDispose query = new FlowMessageDispose();
        query.setBussId("999");
        query.setDelFlag("1");

        FlowMessageDisposeController.enforceRecipientScope(query, 100L, false);

        assertEquals("100", query.getBussId());
        assertEquals("0", query.getDelFlag());
    }

    @Test
    void globalListPermissionMayRetainExplicitRecipientFilterButStillRequiresActiveRows()
    {
        FlowMessageDispose query = new FlowMessageDispose();
        query.setBussId("200");
        query.setDelFlag("1");

        FlowMessageDisposeController.enforceRecipientScope(query, 100L, true);

        assertEquals("200", query.getBussId());
        assertEquals("0", query.getDelFlag());
    }

    private static void assertPermission(String name, Class<?>[] params, String expected) throws Exception
    {
        Method method = FlowMessageDisposeController.class.getMethod(name, params);
        PreAuthorize authorization = method.getAnnotation(PreAuthorize.class);
        assertNotNull(authorization, name + " must have a permission annotation");
        assertEquals(expected, authorization.value());
    }
}
