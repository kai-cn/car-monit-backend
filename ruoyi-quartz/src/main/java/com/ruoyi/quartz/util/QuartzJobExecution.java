package com.ruoyi.quartz.util;

import org.quartz.JobExecutionContext;
import com.ruoyi.quartz.domain.SysJob;

/**
 * 允许并发执行的 Quartz Job 实现。
 *
 * <p>该类未标注 DisallowConcurrentExecution，具体任务方法由 JobInvokeUtil 根据 invokeTarget 反射调用；
 * 是否并发由 ScheduleUtils 根据 SysJob.concurrent 选择本类。</p>
 *
 * @author ruoyi
 */
public class QuartzJobExecution extends AbstractQuartzJob
{
    @Override
    protected void doExecute(JobExecutionContext context, SysJob sysJob) throws Exception
    {
        JobInvokeUtil.invokeMethod(sysJob);
    }
}
