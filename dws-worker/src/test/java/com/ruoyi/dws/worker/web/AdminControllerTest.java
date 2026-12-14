package com.ruoyi.dws.worker.web;

import com.ruoyi.dws.worker.config.DwsWorkerProperties;
import com.ruoyi.dws.worker.job.CarWarningSyncJob;
import com.ruoyi.dws.worker.job.DwsAggregateJob;
import com.ruoyi.dws.worker.job.JobBusyException;
import com.ruoyi.dws.worker.job.JobExecutor;
import com.ruoyi.dws.worker.job.JobStateRegistry;
import com.ruoyi.dws.worker.job.PlateColorDictJob;
import org.junit.jupiter.api.BeforeEach;
import org.junit.jupiter.api.Test;
import org.springframework.test.web.servlet.MockMvc;
import org.springframework.test.web.servlet.setup.MockMvcBuilders;

import static org.mockito.ArgumentMatchers.any;
import static org.mockito.ArgumentMatchers.anyString;
import static org.mockito.ArgumentMatchers.eq;
import static org.mockito.Mockito.mock;
import static org.mockito.Mockito.when;
import static org.springframework.test.web.servlet.request.MockMvcRequestBuilders.get;
import static org.springframework.test.web.servlet.request.MockMvcRequestBuilders.post;
import static org.springframework.test.web.servlet.result.MockMvcResultMatchers.jsonPath;
import static org.springframework.test.web.servlet.result.MockMvcResultMatchers.status;

/**
 * 管理端点的三条边界：默认拒绝、令牌校验、锁冲突映射 409。
 *
 * <p>409 与 500 的区别不是洁癖：500 会让运维去查数据/代码，409 明确告诉他
 * "这台机器不该写，去找持有锁的那台"。</p>
 */
class AdminControllerTest {

    private DwsWorkerProperties properties;
    private JobExecutor executor;
    private MockMvc mvc;

    @BeforeEach
    void setUp() {
        properties = new DwsWorkerProperties();
        properties.getWorker().setSchema("jl_test");
        executor = mock(JobExecutor.class);
        AdminController controller = new AdminController(properties, executor, new JobStateRegistry(),
                mock(DwsAggregateJob.class), mock(CarWarningSyncJob.class), mock(PlateColorDictJob.class));
        mvc = MockMvcBuilders.standaloneSetup(controller).build();
    }

    @Test
    void deniesByDefaultWhenNoTokenConfigured() throws Exception {
        mvc.perform(get("/admin/state"))
                .andExpect(status().isForbidden())
                .andExpect(jsonPath("$.error").exists());
    }

    @Test
    void rejectsWrongToken() throws Exception {
        properties.getWorker().getAdmin().setToken("s3cret");
        mvc.perform(get("/admin/state").header("X-Admin-Token", "wrong"))
                .andExpect(status().isForbidden());
    }

    @Test
    void returnsStateWithValidToken() throws Exception {
        properties.getWorker().getAdmin().setToken("s3cret");
        mvc.perform(get("/admin/state").header("X-Admin-Token", "s3cret"))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.schema").value("jl_test"));
    }

    @Test
    void allowsAnonymousOnlyWhenExplicitlyEnabled() throws Exception {
        properties.getWorker().getAdmin().setAllowAnonymous(true);
        mvc.perform(get("/admin/state"))
                .andExpect(status().isOk());
    }

    @Test
    void mapsBusyLockTo409() throws Exception {
        properties.getWorker().getAdmin().setAllowAnonymous(true);
        when(executor.run(eq("aggregate"), any()))
                .thenThrow(new JobBusyException("aggregate", "host-b/42/deadbeef"));

        mvc.perform(post("/admin/jobs/aggregate"))
                .andExpect(status().isConflict())
                .andExpect(jsonPath("$.owner").value("host-b/42/deadbeef"));
    }

    @Test
    void unknownJobReturns404WithAvailableList() throws Exception {
        properties.getWorker().getAdmin().setAllowAnonymous(true);
        mvc.perform(post("/admin/jobs/nope"))
                .andExpect(status().isNotFound())
                .andExpect(jsonPath("$.available").isArray());
    }

    @Test
    void invalidWindowReturns400() throws Exception {
        properties.getWorker().getAdmin().setAllowAnonymous(true);
        when(executor.run(eq("aggregate"), any())).thenAnswer(invocation -> {
            throw new IllegalArgumentException("startTime 必须早于 endTime");
        });
        mvc.perform(post("/admin/jobs/aggregate").param("start", "2026-12-14").param("end", "2026-12-13"))
                .andExpect(status().isBadRequest());
    }
}
