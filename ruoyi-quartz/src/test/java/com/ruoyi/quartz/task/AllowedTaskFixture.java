package com.ruoyi.quartz.task;

import java.util.concurrent.atomic.AtomicInteger;

/**
 * 仅供 JobInvokeUtil 安全回归测试使用的任务类。
 */
public class AllowedTaskFixture
{
    public static final AtomicInteger INVOCATIONS = new AtomicInteger();
    public static final AtomicInteger STATIC_INVOCATIONS = new AtomicInteger();

    public void execute()
    {
        INVOCATIONS.incrementAndGet();
    }

    public static void staticExecute()
    {
        STATIC_INVOCATIONS.incrementAndGet();
    }
}
