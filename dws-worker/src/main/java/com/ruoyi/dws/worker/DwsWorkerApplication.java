package com.ruoyi.dws.worker;

import org.springframework.boot.SpringApplication;
import org.springframework.boot.autoconfigure.SpringBootApplication;
import org.springframework.scheduling.annotation.EnableScheduling;

/**
 * DWS 预聚合独立工作进程。
 *
 * <p>T-11「迁写」的落地单元：把原先住在 API 进程里的 {@code DwsEtlService}
 * （以及同样直连 MySQL 的 car-warning 采集、车牌字典加载）搬到一个只读源库、
 * 只写 DWS 的独立进程。API 进程从此不再持有任何 MySQL 连接。</p>
 *
 * <p>为什么必须是独立进程而不是"API 里的一个开关"：</p>
 * <ol>
 *   <li>写域隔离：{@code jl_data01.dws_*} 的写权限只授给本进程的数据库账号；</li>
 *   <li>单写入者：本进程用数据库行锁做 fencing，副本数可以 >1，但同一时刻只有一个在写；</li>
 *   <li>故障隔离：ETL 慢查询/源库抖动不会拖垮在线接口的连接池。</li>
 * </ol>
 */
@SpringBootApplication
@EnableScheduling
public class DwsWorkerApplication {

    public static void main(String[] args) {
        SpringApplication.run(DwsWorkerApplication.class, args);
    }
}
