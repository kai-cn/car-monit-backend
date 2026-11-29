package com.ruoyi.web.controller.flow;

import com.ruoyi.flow.domain.FlowCurrentNode;
import org.junit.jupiter.api.Test;
import org.springframework.security.access.prepost.PreAuthorize;
import org.springframework.web.bind.annotation.DeleteMapping;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.PutMapping;

import java.lang.reflect.Method;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertNotNull;

/**
 * Verifies workflow-node admin endpoints and current-user workflow actions are permission-gated.
 */
class FlowCurrentNodeControllerPermissionTest
{
    @Test
    void genericWorkflowNodeManagementRequiresApplicationListPermission() throws Exception
    {
        assertPermission("list", new Class<?>[] { FlowCurrentNode.class }, "@ss.hasPermi('flow:applyinfo:list')");
        assertPermission("export", new Class<?>[] { FlowCurrentNode.class }, "@ss.hasPermi('flow:applyinfo:list')");
        assertPermission("getInfo", new Class<?>[] { String.class }, "@ss.hasPermi('flow:applyinfo:list')");
        assertPermission("getInfoByBillId", new Class<?>[] { String.class }, "@ss.hasPermi('flow:applyinfo:list')");
        assertPermission("add", new Class<?>[] { FlowCurrentNode.class }, "@ss.hasPermi('flow:applyinfo:list')");
        assertPermission("edit", new Class<?>[] { FlowCurrentNode.class }, "@ss.hasPermi('flow:applyinfo:list')");
        assertPermission("remove", new Class<?>[] { String[].class }, "@ss.hasPermi('flow:applyinfo:list')");
    }

    @Test
    void currentUserWorkflowActionsRequireApplicationQueryPermission() throws Exception
    {
        assertPermission("saveFlowAuit", new Class<?>[] { FlowCurrentNode.class }, "@ss.hasPermi('flow:applyinfo:query')");
        assertPermission("submitReturn", new Class<?>[] { FlowCurrentNode.class }, "@ss.hasPermi('flow:applyinfo:query')");
        assertPermission("submitEntrustFlow", new Class<?>[] { FlowCurrentNode.class }, "@ss.hasPermi('flow:applyinfo:query')");
    }

    private static void assertPermission(String name, Class<?>[] parameters, String expected) throws Exception
    {
        Method method = FlowCurrentNodeController.class.getMethod(name, parameters);
        PreAuthorize authorization = method.getAnnotation(PreAuthorize.class);
        assertNotNull(authorization, name + " must have an active permission annotation");
        assertEquals(expected, authorization.value());

        assertNotNull(method.getAnnotation(GetMapping.class)
                == null ? method.getAnnotation(PostMapping.class) == null
                ? method.getAnnotation(PutMapping.class) == null
                ? method.getAnnotation(DeleteMapping.class) : method.getAnnotation(PutMapping.class)
                : method.getAnnotation(PostMapping.class)
                : method.getAnnotation(GetMapping.class));
    }
}
