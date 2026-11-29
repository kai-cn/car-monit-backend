package com.ruoyi.quartz.util;

import org.quartz.DisallowConcurrentExecution;
import org.quartz.JobExecutionContext;
import com.ruoyi.quartz.domain.SysJob;

/**
 * 禁止同一 JobDetail 并发执行的 Quartz Job 实现。
 *
 * <p>DisallowConcurrentExecution 作用于该 Job 类对应的 JobKey；不同 JobKey 的任务仍可并发执行。
 * 具体任务方法由 JobInvokeUtil 根据 invokeTarget 反射调用。</p>
 *
 * @author ruoyi
 */
@DisallowConcurrentExecution
public class QuartzDisallowConcurrentExecution extends AbstractQuartzJob
{
    @Override
    protected void doExecute(JobExecutionContext context, SysJob sysJob) throws Exception
    {
        JobInvokeUtil.invokeMethod(sysJob);
    }
}
