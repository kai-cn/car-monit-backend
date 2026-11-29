package com.ruoyi.web.controller.base;

import com.ruoyi.base.domain.Geometry;
import org.junit.jupiter.api.Test;
import org.springframework.security.access.prepost.PreAuthorize;
import org.springframework.web.bind.annotation.GetMapping;

import java.lang.reflect.Method;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertNotNull;

/**
 * Verifies route-level authorization for geometry synchronization and detail lookup.
 */
class GeometryControllerPermissionTest
{
    @Test
    void fullGeometrySyncRequiresExistingEditPermission() throws Exception
    {
        assertPermission("syncAllGeometry", new Class<?>[0], "base:geometry:edit", "/syncAllGeometry");
    }

    @Test
    void manualGeometrySyncRequiresExistingAddPermission() throws Exception
    {
        assertPermission("syncAllGeometry1", new Class<?>[] { Geometry.class },
                "base:geometry:add", "/syncAllGeometry1");
    }

    @Test
    void geometryDetailRequiresExistingListPermission() throws Exception
    {
        assertPermission("getInfo", new Class<?>[] { Integer.class },
                "base:geometry:list", "/{ID}");
    }

    private static void assertPermission(String methodName, Class<?>[] parameters,
                                         String permission, String route) throws Exception
    {
        Method method = GeometryController.class.getMethod(methodName, parameters);
        PreAuthorize authorization = method.getAnnotation(PreAuthorize.class);
        assertNotNull(authorization);
        assertEquals("@ss.hasPermi('" + permission + "')", authorization.value());

        GetMapping mapping = method.getAnnotation(GetMapping.class);
        assertNotNull(mapping);
        assertEquals(route, mapping.value()[0]);
    }
}
