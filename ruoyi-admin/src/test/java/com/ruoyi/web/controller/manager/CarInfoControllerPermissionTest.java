package com.ruoyi.web.controller.manager;

import com.ruoyi.manager.domain.CarInfo;
import org.junit.jupiter.api.Test;
import org.springframework.security.access.prepost.PreAuthorize;
import org.springframework.web.multipart.MultipartFile;
import org.springframework.web.bind.annotation.PostMapping;

import java.lang.reflect.Method;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertNotNull;

/**
 * 重点车辆新增和导入接口权限回归测试。
 */
class CarInfoControllerPermissionTest
{
    @Test
    void createAndImportRequireExistingAddPermission() throws Exception
    {
        assertPermission("add", new Class<?>[] { CarInfo.class });
        assertPermission("doImport", new Class<?>[] { MultipartFile.class });
    }

    private static void assertPermission(String methodName, Class<?>[] parameterTypes) throws Exception
    {
        Method method = CarInfoController.class.getMethod(methodName, parameterTypes);
        PreAuthorize annotation = method.getAnnotation(PreAuthorize.class);
        assertNotNull(annotation, methodName + " must require a function permission");
        assertEquals("@ss.hasPermi('manager:carinfo:add')", annotation.value());

        PostMapping mapping = method.getAnnotation(PostMapping.class);
        assertNotNull(mapping);
        assertEquals(methodName.equals("add") ? 0 : 1, mapping.value().length);
        if ("doImport".equals(methodName))
        {
            assertEquals("/import", mapping.value()[0]);
        }
    }
}
