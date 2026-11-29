package com.ruoyi.web.controller.manager;

import com.ruoyi.common.core.domain.AjaxResult;
import com.ruoyi.system.domain.CarExceptRecord;
import org.junit.jupiter.api.Test;
import org.springframework.security.access.prepost.PreAuthorize;
import org.springframework.web.multipart.MultipartFile;
import org.springframework.web.bind.annotation.*;

import javax.servlet.http.HttpServletResponse;
import java.lang.reflect.Method;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertNotNull;

/**
 * 异常车辆流水 Controller 方法级授权回归测试。
 */
class CarExceptRecordControllerPermissionTest
{
    @Test
    void queryAndMutationRoutesUseExistingMenuPermissions() throws Exception
    {
        assertPermission("list", new Class<?>[] { CarExceptRecord.class }, "manager:exceptrecord:list");
        assertPermission("listCarNo", new Class<?>[] { CarExceptRecord.class }, "manager:exceptrecord:list");
        assertPermission("listCarOrgId", new Class<?>[] { CarExceptRecord.class }, "manager:exceptrecord:list");
        assertPermission("listExceptId", new Class<?>[] { CarExceptRecord.class }, "manager:exceptrecord:list");
        assertPermission("exceptRecordCount", new Class<?>[] { CarExceptRecord.class }, "manager:exceptrecord:list");

        assertPermission("getInfo", new Class<?>[] { String.class }, "manager:exceptrecord:query");
        assertPermission("getConfirmId", new Class<?>[] { String.class }, "manager:exceptrecord:query");

        assertPermission("export", new Class<?>[] { CarExceptRecord.class, HttpServletResponse.class },
                "manager:exceptrecord:export");
        assertPermission("exportOrgId", new Class<?>[] { CarExceptRecord.class, HttpServletResponse.class },
                "manager:exceptrecord:export");

        assertPermission("add", new Class<?>[] { CarExceptRecord.class }, "manager:exceptrecord:add");
        assertPermission("edit", new Class<?>[] { CarExceptRecord.class }, "manager:exceptrecord:edit");
        assertPermission("remove", new Class<?>[] { String[].class }, "manager:exceptrecord:remove");

        // The seed data has no separate except-record import permission; import is a data-creation operation.
        assertPermission("doImport", new Class<?>[] { MultipartFile.class }, "manager:exceptrecord:add");
    }

    private static void assertPermission(String methodName, Class<?>[] parameterTypes, String permission)
            throws Exception
    {
        Method method = CarExceptRecordController.class.getMethod(methodName, parameterTypes);
        PreAuthorize annotation = method.getAnnotation(PreAuthorize.class);
        assertNotNull(annotation, methodName + " must require a function permission");
        assertEquals("@ss.hasPermi('" + permission + "')", annotation.value(), methodName);
    }
}
