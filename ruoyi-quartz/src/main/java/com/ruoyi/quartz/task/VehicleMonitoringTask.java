package com.ruoyi.quartz.task;

import com.ruoyi.base.domain.*;
import com.ruoyi.base.service.*;
import com.ruoyi.base.service.forest.HttpBaseInfoApiService;
import com.ruoyi.common.constant.Constants;
import com.ruoyi.common.core.redis.RedisCache;
import lombok.extern.log4j.Log4j;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.stereotype.Component;
import org.springframework.transaction.annotation.Transactional;

import jakarta.annotation.Resource;
import java.util.List;

@Log4j
@Component("vehicleMonitoringTask")
public class VehicleMonitoringTask {

    @Resource
    private HttpBaseInfoApiService httpBaseInfoApiService;

    @Autowired
    private IOdsSzdnSectionService odsSzdnSectionService;
    @Autowired
    private IOdsYhglVBaseOrgService odsYhglVBaseOrgService;
    @Autowired
    private IOdsSzdnGantryService odsSzdnGantryService;
    @Autowired
    private IOdsSzdnTollService odsSzdnTollService;
    @Autowired
    private IDwdLcztSfzjcxxService dwdLcztSfzjcxxService;
    @Autowired
    private IDwdLcztFwqjcxxService dwdLcztFwqjcxxService;
    @Autowired
    private IDwdLcztSfsjcxxService dwdLcztSfsjcxxService;
    @Autowired
    private RedisCache redisCache;


    /**
     * 同步机构信息
     */
    @Transactional(rollbackFor = Exception.class)
    public void syncOrgInfo() {
        log.info("基础数据已改为由 backend 直接查询 API，停止本地同步: syncOrgInfo");
    }


    /**
     * 同步路段信息
     */
    @Transactional(rollbackFor = Exception.class)
    public void syncSectionInfo(){
        log.info("基础数据已改为由 backend 直接查询 API，停止本地同步: syncSectionInfo");
    }



    /**
     * 同步门架信息
     */
    @Transactional(rollbackFor = Exception.class)
    public void syncGantryInfo(){
        log.info("基础数据已改为由 backend 直接查询 API，停止本地同步: syncGantryInfo");
    }


    /**
     * 同步服务区信息
     */
    @Transactional(rollbackFor = Exception.class)
    public void syncServiceAreaInfoInfo(){
        log.info("基础数据已改为由 backend 直接查询 API，停止本地同步: syncServiceAreaInfoInfo");
    }

    /**
     * 同步收费所信息
     */
    @Transactional(rollbackFor = Exception.class)
    public void syncTollBoothInfoInfo(){
        log.info("基础数据已改为由 backend 直接查询 API，停止本地同步: syncTollBoothInfoInfo");
    }

    /**
     * 同步收费站基础信息位置
     */
    @Transactional(rollbackFor = Exception.class)
    public void syncSfzjcxxInfoInfo(){
        log.info("基础数据已改为由 backend 直接查询 API，停止本地同步: syncSfzjcxxInfoInfo");
    }

    /**
     * 同步收费站信息
     */
    @Transactional(rollbackFor = Exception.class)
    public void syncTollStationInfo(){
        log.info("基础数据已改为由 backend 直接查询 API，停止本地同步: syncTollStationInfo");
    }



}
