package com.ruoyi.quartz.util;

import com.ruoyi.quartz.domain.SysJob;
import com.ruoyi.quartz.task.AllowedTaskFixture;
import org.junit.jupiter.api.BeforeEach;
import org.junit.jupiter.api.Test;

import java.util.List;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertFalse;
import static org.junit.jupiter.api.Assertions.assertThrows;
import static org.junit.jupiter.api.Assertions.assertTrue;

/**
 * Quartz 反射调用目标白名单与参数解析回归测试。
 */
class JobInvokeUtilSecurityTest
{
    @BeforeEach
    void resetFixture()
    {
        AllowedTaskFixture.INVOCATIONS.set(0);
        AllowedTaskFixture.STATIC_INVOCATIONS.set(0);
    }

    @Test
    void allowsPublicInstanceMethodInsideTrustedTaskPackage() throws Exception
    {
        SysJob job = new SysJob();
        job.setInvokeTarget("com.ruoyi.quartz.task.AllowedTaskFixture.execute");

        JobInvokeUtil.invokeMethod(job);

        assertEquals(1, AllowedTaskFixture.INVOCATIONS.get());
    }

    @Test
    void rejectsRuntimeClassBeforeClassLoading()
    {
        SysJob job = new SysJob();
        job.setInvokeTarget("java.lang.Runtime.getRuntime");

        assertThrows(SecurityException.class, () -> JobInvokeUtil.invokeMethod(job));
    }

    @Test
    void rejectsLookalikePackageOutsideTrustedBoundary()
    {
        assertFalse(JobInvokeUtil.isAllowedTaskClass("com.ruoyi.quartz.taskx.AllowedTaskFixture"));
        assertFalse(JobInvokeUtil.isAllowedTaskClass("com.ruoyi.quartz.task..AllowedTaskFixture"));
        assertFalse(JobInvokeUtil.isAllowedTaskClass("com.ruoyi.system.task.AllowedTaskFixture"));
    }

    @Test
    void rejectsStaticTaskMethods()
    {
        SysJob job = new SysJob();
        job.setInvokeTarget("com.ruoyi.quartz.task.AllowedTaskFixture.staticExecute");

        assertThrows(SecurityException.class, () -> JobInvokeUtil.invokeMethod(job));
        assertEquals(0, AllowedTaskFixture.STATIC_INVOCATIONS.get());
    }

    @Test
    void preservesSpringBeanTargetRouting()
    {
        String target = "vehicleMonitoringTask.syncOrgInfo";
        String beanName = JobInvokeUtil.getBeanName(target);

        assertEquals("vehicleMonitoringTask", beanName);
        assertFalse(JobInvokeUtil.isValidClassName(beanName));
    }

    @Test
    void parsesExistingDefaultTaskArgumentTypes()
    {
        List<Object[]> params = JobInvokeUtil.getMethodParams(
                "ryTask.ryMultipleParams('ry', true, 2000L, 316.50D, 100)");

        assertEquals(5, params.size());
        assertEquals("ry", params.get(0)[0]);
        assertEquals(Boolean.TRUE, params.get(1)[0]);
        assertEquals(Long.valueOf(2000L), params.get(2)[0]);
        assertEquals(Double.valueOf(316.50D), params.get(3)[0]);
        assertEquals(Integer.valueOf(100), params.get(4)[0]);
        assertTrue(JobInvokeUtil.isAllowedTaskClass("com.ruoyi.quartz.task.RyTask"));
    }
}
