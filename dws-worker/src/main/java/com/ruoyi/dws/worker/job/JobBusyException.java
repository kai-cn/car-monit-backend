package com.ruoyi.dws.worker.job;

/** 单写入者锁被别的实例持有时抛出；管理端点映射为 409，不是 500。 */
public class JobBusyException extends RuntimeException {

    private final String job;
    private final String owner;

    public JobBusyException(String job, String owner) {
        super("作业 " + job + " 正被实例 " + owner + " 执行（单写入者锁未释放）");
        this.job = job;
        this.owner = owner;
    }

    public String getJob() {
        return job;
    }

    public String getOwner() {
        return owner;
    }
}
