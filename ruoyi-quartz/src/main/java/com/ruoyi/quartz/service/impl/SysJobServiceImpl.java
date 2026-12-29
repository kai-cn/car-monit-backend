package com.ruoyi.quartz.service.impl;

import java.util.List;
import jakarta.annotation.PostConstruct;
import org.quartz.JobDataMap;
import org.quartz.JobKey;
import org.quartz.Scheduler;
import org.quartz.SchedulerException;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;
import com.ruoyi.common.constant.ScheduleConstants;
import com.ruoyi.common.exception.job.TaskException;
import com.ruoyi.quartz.domain.SysJob;
import com.ruoyi.quartz.mapper.SysJobMapper;
import com.ruoyi.quartz.service.ISysJobService;
import com.ruoyi.quartz.util.CronUtils;
import com.ruoyi.quartz.util.ScheduleUtils;

/**
 * 定时任务数据库记录与 Quartz Scheduler 状态之间的协调服务。
 *
 * <p>新增、删除、暂停、恢复和更新操作会同时调用数据库 Mapper 与 Quartz Scheduler。
 * Spring 数据库事务不能自动回滚已成功执行的 Scheduler 副作用；两侧状态一致性需结合异常处理和后续同步机制评估。</p>
 *
 * @author ruoyi
 */
@Service
public class SysJobServiceImpl implements ISysJobService
{
    @Autowired
    private Scheduler scheduler;

    @Autowired
    private SysJobMapper jobMapper;

    /**
     * 项目启动时，初始化定时器 主要是防止手动修改数据库导致未同步到定时任务处理（注：不能手动修改数据库ID和任务组名，否则会导致脏数据）
     */
    @PostConstruct
    public void init() throws SchedulerException, TaskException
    {
        scheduler.clear();
        List<SysJob> jobList = jobMapper.selectJobAll();
        for (SysJob job : jobList)
        {
            ScheduleUtils.createScheduleJob(scheduler, job);
        }
    }

    /**
     * 获取quartz调度器的计划任务列表
     * 
     * @param job 调度信息
     * @return
     */
    @Override
    public List<SysJob> selectJobList(SysJob job)
    {
        return jobMapper.selectJobList(job);
    }

    /**
     * 通过调度任务ID查询调度信息
     * 
     * @param jobId 调度任务ID
     * @return 调度任务对象信息
     */
    @Override
    public SysJob selectJobById(Long jobId)
    {
        return jobMapper.selectJobById(jobId);
    }

    /**
     * 将任务数据库状态更新为暂停；仅当数据库更新行数大于零时调用 Quartz 暂停对应 Job。
     *
     * <p>数据库更新处于 Spring 事务中，但 Scheduler 操作不是同一数据库事务资源。</p>
     *
     * @param job 调度信息，需包含任务 ID 和任务组
     * @return 数据库更新行数
     */
    @Override
    @Transactional
    public int pauseJob(SysJob job) throws SchedulerException
    {
        Long jobId = job.getJobId();
        String jobGroup = job.getJobGroup();
        job.setStatus(ScheduleConstants.Status.PAUSE.getValue());
        int rows = jobMapper.updateJob(job);
        if (rows > 0)
        {
            scheduler.pauseJob(ScheduleUtils.getJobKey(jobId, jobGroup));
        }
        return rows;
    }

    /**
     * 将任务数据库状态更新为正常；仅当数据库更新行数大于零时调用 Quartz 恢复对应 Job。
     *
     * <p>数据库更新处于 Spring 事务中，但 Scheduler 操作不是同一数据库事务资源。</p>
     *
     * @param job 调度信息，需包含任务 ID 和任务组
     * @return 数据库更新行数
     */
    @Override
    @Transactional
    public int resumeJob(SysJob job) throws SchedulerException
    {
        Long jobId = job.getJobId();
        String jobGroup = job.getJobGroup();
        job.setStatus(ScheduleConstants.Status.NORMAL.getValue());
        int rows = jobMapper.updateJob(job);
        if (rows > 0)
        {
            scheduler.resumeJob(ScheduleUtils.getJobKey(jobId, jobGroup));
        }
        return rows;
    }

    /**
     * 删除任务数据库记录；仅当数据库删除行数大于零时，再从 Quartz Scheduler 删除对应 Job。
     *
     * <p>数据库删除与 Scheduler 删除不构成一个原子事务；任一侧失败时需检查两侧实际状态。</p>
     *
     * @param job 调度信息，需包含任务 ID 和任务组
     * @return 数据库删除行数
     */
    @Override
    @Transactional
    public int deleteJob(SysJob job) throws SchedulerException
    {
        Long jobId = job.getJobId();
        String jobGroup = job.getJobGroup();
        int rows = jobMapper.deleteJobById(jobId);
        if (rows > 0)
        {
            scheduler.deleteJob(ScheduleUtils.getJobKey(jobId, jobGroup));
        }
        return rows;
    }

    /**
     * 按任务 ID 顺序查询任务记录并逐个调用 deleteJob 删除数据库记录和 Quartz Job。
     *
     * <p>批量方法自身开启数据库事务；内部对 deleteJob 的 this 调用不会再次经过 Spring 事务代理，
     * 但仍在本方法已开启的事务上下文中执行数据库操作。Quartz 删除副作用不受数据库回滚自动恢复。</p>
     *
     * @param jobIds 需要删除的任务 ID
     * @throws SchedulerException Quartz 删除任务失败时抛出
     */
    @Override
    @Transactional
    public void deleteJobByIds(Long[] jobIds) throws SchedulerException
    {
        for (Long jobId : jobIds)
        {
            SysJob job = jobMapper.selectJobById(jobId);
            deleteJob(job);
        }
    }

    /**
     * 任务调度状态修改
     * 
     * @param job 调度信息
     */
    @Override
    @Transactional
    public int changeStatus(SysJob job) throws SchedulerException
    {
        int rows = 0;
        String status = job.getStatus();
        if (ScheduleConstants.Status.NORMAL.getValue().equals(status))
        {
            rows = resumeJob(job);
        }
        else if (ScheduleConstants.Status.PAUSE.getValue().equals(status))
        {
            rows = pauseJob(job);
        }
        return rows;
    }

    /**
     * 立即运行任务
     * 
     * @param job 调度信息
     */
    @Override
    @Transactional
    public void run(SysJob job) throws SchedulerException
    {
        Long jobId = job.getJobId();
        String jobGroup = job.getJobGroup();
        SysJob properties = selectJobById(job.getJobId());
        // 参数
        JobDataMap dataMap = new JobDataMap();
        dataMap.put(ScheduleConstants.TASK_PROPERTIES, properties);
        scheduler.triggerJob(ScheduleUtils.getJobKey(jobId, jobGroup), dataMap);
    }

    /**
     * 先将任务状态设为暂停并写入数据库；数据库插入成功后再创建 Quartz Job。
     *
     * <p>数据库写入由 Spring 事务管理，Quartz 创建操作不属于该数据库事务。</p>
     *
     * @param job 调度信息
     * @return 数据库插入行数
     * @throws SchedulerException Quartz 调度操作失败时抛出
     * @throws TaskException 任务配置或调度创建失败时抛出
     */
    @Override
    @Transactional
    public int insertJob(SysJob job) throws SchedulerException, TaskException
    {
        job.setStatus(ScheduleConstants.Status.PAUSE.getValue());
        int rows = jobMapper.insertJob(job);
        if (rows > 0)
        {
            ScheduleUtils.createScheduleJob(scheduler, job);
        }
        return rows;
    }

    /**
     * 先读取原任务组，再更新数据库任务信息；数据库更新成功后同步更新 Quartz Job。
     *
     * <p>数据库事务不会自动撤销已经成功执行的 Scheduler 更新。</p>
     *
     * @param job 新的任务调度信息
     * @return 数据库更新行数
     * @throws SchedulerException Quartz 调度操作失败时抛出
     * @throws TaskException 任务配置或调度更新失败时抛出
     */
    @Override
    @Transactional
    public int updateJob(SysJob job) throws SchedulerException, TaskException
    {
        SysJob properties = selectJobById(job.getJobId());
        int rows = jobMapper.updateJob(job);
        if (rows > 0)
        {
            updateSchedulerJob(job, properties.getJobGroup());
        }
        return rows;
    }

    /**
     * 更新任务
     * 
     * @param job 任务对象
     * @param jobGroup 任务组名
     */
    public void updateSchedulerJob(SysJob job, String jobGroup) throws SchedulerException, TaskException
    {
        Long jobId = job.getJobId();
        // 判断是否存在
        JobKey jobKey = ScheduleUtils.getJobKey(jobId, jobGroup);
        if (scheduler.checkExists(jobKey))
        {
            // 防止创建时存在数据问题 先移除，然后在执行创建操作
            scheduler.deleteJob(jobKey);
        }
        ScheduleUtils.createScheduleJob(scheduler, job);
    }

    /**
     * 校验cron表达式是否有效
     * 
     * @param cronExpression 表达式
     * @return 结果
     */
    @Override
    public boolean checkCronExpressionIsValid(String cronExpression)
    {
        return CronUtils.isValid(cronExpression);
    }
}
