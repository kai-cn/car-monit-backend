package com.ruoyi.generator.service;

import com.ruoyi.common.exception.CustomException;
import com.ruoyi.generator.controller.GenController;
import com.ruoyi.generator.domain.GenTable;
import org.junit.jupiter.api.AfterEach;
import org.junit.jupiter.api.BeforeEach;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.Assumptions;
import org.junit.jupiter.api.io.TempDir;
import org.springframework.security.access.prepost.PreAuthorize;

import java.io.IOException;
import java.lang.reflect.Method;
import java.nio.file.Files;
import java.nio.file.Path;
import java.util.UUID;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertThrows;
import static org.junit.jupiter.api.Assertions.assertTrue;

/**
 * 代码生成输出路径边界与 Controller 权限注解回归测试。
 */
class GenPathSecurityTest
{
    private static final String ROOT_PROPERTY = "ruoyi.generator.allowed-root";

    @TempDir
    Path tempDir;

    private String originalRoot;

    @BeforeEach
    void configureAllowedRoot()
    {
        originalRoot = System.getProperty(ROOT_PROPERTY);
        System.setProperty(ROOT_PROPERTY, tempDir.toString());
    }

    @AfterEach
    void restoreAllowedRoot()
    {
        if (originalRoot == null)
        {
            System.clearProperty(ROOT_PROPERTY);
        }
        else
        {
            System.setProperty(ROOT_PROPERTY, originalRoot);
        }
    }

    @Test
    void defaultProjectSourcePathRemainsSupported()
    {
        GenTable table = validTable("/");
        String target = GenTableServiceImpl.getGenPath(table, "vm/java/domain.java.vm");

        assertEquals(tempDir.resolve("src/main/java/com/example/domain/Vehicle.java").normalize().toString(), target);
    }

    @Test
    void customDirectoryInsideAllowedRootRemainsSupported()
    {
        GenTable table = validTable("generated");
        String target = GenTableServiceImpl.getGenPath(table, "vm/java/domain.java.vm");

        assertEquals(tempDir.resolve("generated/main/java/com/example/domain/Vehicle.java").normalize().toString(), target);
    }

    @Test
    void rejectsAbsoluteOutputRootOutsideConfiguredBoundary()
    {
        GenTable table = validTable(tempDir.getParent().resolve("outside-generator-root").toString());

        assertThrows(CustomException.class,
                () -> GenTableServiceImpl.getGenPath(table, "vm/java/domain.java.vm"));
    }

    @Test
    void rejectsClassNameTraversalInTemplateOutput()
    {
        GenTable table = validTable("/");
        table.setClassName("../../../../../../outside");

        assertThrows(CustomException.class,
                () -> GenTableServiceImpl.getGenPath(table, "vm/java/domain.java.vm"));
    }

    @Test
    void rejectsModuleNameTraversalInMapperOutput()
    {
        GenTable table = validTable("/");
        table.setModuleName("../../../../../../outside");

        assertThrows(CustomException.class,
                () -> GenTableServiceImpl.getGenPath(table, "vm/xml/mapper.xml.vm"));
    }

    @Test
    void rejectsBusinessNameTraversalInVueOutput()
    {
        GenTable table = validTable("/");
        table.setBusinessName("../../../../../../outside");

        assertThrows(CustomException.class,
                () -> GenTableServiceImpl.getGenPath(table, "vm/vue/index.vue.vm"));
    }

    @Test
    void rejectsSymlinkThatEscapesAllowedRoot() throws IOException
    {
        Path outside = tempDir.getParent().resolve("generator-outside-" + UUID.randomUUID());
        Files.createDirectories(outside);
        Path link = tempDir.resolve("outside-link");
        try
        {
            Files.createSymbolicLink(link, outside);
        }
        catch (UnsupportedOperationException | IOException | SecurityException e)
        {
            Assumptions.assumeTrue(false, "Symbolic links are not available in this test environment");
            return;
        }

        GenTable table = validTable(link.toString());
        assertThrows(CustomException.class,
                () -> GenTableServiceImpl.getGenPath(table, "vm/java/domain.java.vm"));
    }

    @Test
    void emptyGenPathDefaultsToProjectSourceDirectory()
    {
        GenTable table = validTable(null);
        String target = GenTableServiceImpl.getGenPath(table, "vm/java/domain.java.vm");

        assertTrue(target.startsWith(tempDir.resolve("src").normalize().toString()));
    }

    @Test
    void generatorReadHelpersRequireListPermission() throws Exception
    {
        assertPermission("getAllGenerateTableList", GenTable.class);
        assertPermission("getColumnList", com.ruoyi.generator.domain.GenTableColumn.class);
        assertPermission("getAllColumnList", com.ruoyi.generator.domain.GenTableColumn.class);
    }

    private static void assertPermission(String methodName, Class<?> parameterType) throws Exception
    {
        Method method = GenController.class.getMethod(methodName, parameterType);
        PreAuthorize annotation = method.getAnnotation(PreAuthorize.class);
        assertEquals("@ss.hasPermi('tool:gen:list')", annotation.value());
    }

    private static GenTable validTable(String genPath)
    {
        GenTable table = new GenTable();
        table.setGenPath(genPath);
        table.setPackageName("com.example");
        table.setModuleName("vehicle");
        table.setClassName("Vehicle");
        table.setBusinessName("vehicle");
        table.setTplCategory("crud");
        return table;
    }
}
