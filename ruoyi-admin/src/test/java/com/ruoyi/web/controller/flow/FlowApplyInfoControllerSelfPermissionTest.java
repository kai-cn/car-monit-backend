package com.ruoyi.web.controller.flow;

import com.ruoyi.flow.domain.FlowApplyInfo;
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
 * Verifies self-service application routes use the existing query permission.
 */
class FlowApplyInfoControllerSelfPermissionTest
{
    private static final String QUERY = "@ss.hasPermi('flow:applyinfo:query')";

    @Test
    void personalListExportAndMutationRoutesRequireQueryPermission() throws Exception
    {
        assertPermission("list", new Class<?>[] { FlowApplyInfo.class }, QUERY, GetMapping.class);
        assertPermission("export", new Class<?>[] { FlowApplyInfo.class }, QUERY, GetMapping.class);
        assertPermission("add", new Class<?>[] { FlowApplyInfo.class }, QUERY, PostMapping.class);
        assertPermission("edit", new Class<?>[] { FlowApplyInfo.class }, QUERY, PutMapping.class);
        assertPermission("remove", new Class<?>[] { String[].class }, QUERY, DeleteMapping.class);
    }

    private static void assertPermission(String name, Class<?>[] parameters,
                                         String expected, Class<?> mappingType) throws Exception
    {
        Method method = FlowApplyInfoController.class.getMethod(name, parameters);
        PreAuthorize authorization = method.getAnnotation(PreAuthorize.class);
        assertNotNull(authorization, name + " must have an active function permission");
        assertEquals(expected, authorization.value());
        assertNotNull(method.getAnnotation((Class) mappingType));
    }
}
