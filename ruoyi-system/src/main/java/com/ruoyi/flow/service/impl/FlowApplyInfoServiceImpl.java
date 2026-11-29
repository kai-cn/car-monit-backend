package com.ruoyi.flow.service.impl;

import com.ruoyi.common.core.domain.AjaxResult;
import com.ruoyi.common.utils.DateUtils;
import com.ruoyi.common.utils.SecurityUtils;
import com.ruoyi.common.utils.StringUtils;
import com.ruoyi.flow.domain.FlowApplyInfo;
import com.ruoyi.flow.mapper.FlowApplyInfoMapper;
import com.ruoyi.flow.service.IFlowApplyInfoService;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

import java.util.Arrays;
import java.util.LinkedHashSet;
import java.util.Set;

import java.util.List;

/**
 * 我的申请Service业务层处理
 * 
 * @author ruoyi
 * @date 2021-05-07
 */
@Service
public class FlowApplyInfoServiceImpl implements IFlowApplyInfoService
{
    @Autowired
    private FlowApplyInfoMapper flowApplyInfoMapper;

    /**
     * 查询我的申请
     * 
     * @param id 我的申请ID
     * @return 我的申请
     */
    @Override
    public FlowApplyInfo selectFlowApplyInfoById(String id)
    {
        return flowApplyInfoMapper.selectFlowApplyInfoById(id);
    }

    /**
     * Checks the persisted creator against the current authenticated user.
     *
     * @param flowApplyInfo persisted application record
     * @return true only when the current user created the record
     */
    @Override
    public boolean isCreatedByCurrentUser(FlowApplyInfo flowApplyInfo)
    {
        return flowApplyInfo != null
                && flowApplyInfo.getCreateBy() != null
                && flowApplyInfo.getCreateBy().equals(SecurityUtils.getUserId());
    }

    /**
     * 查询我的申请列表
     * 
     * @param flowApplyInfo 我的申请
     * @return 我的申请
     */
    @Override
    public List<FlowApplyInfo> selectFlowApplyInfoList(FlowApplyInfo flowApplyInfo)
    {
        return flowApplyInfoMapper.selectFlowApplyInfoList(flowApplyInfo);
    }

    /**
     * 新增或者修改我的申请
     *
     * @param flowApplyInfo 我的申请
     * @return 结果
     */
    @Override
    public AjaxResult saveFlowApplyInfo(FlowApplyInfo flowApplyInfo)
    {
        Long userId = SecurityUtils.getUserId();
        java.sql.Timestamp curDate = DateUtils.getTimestamp();
        if (StringUtils.isNotEmpty(flowApplyInfo.getId()))
        {
            // 修改：先核对数据库中的创建人，再使用带 owner 条件的 UPDATE 防止越权及检查后竞争。
            FlowApplyInfo persisted = flowApplyInfoMapper.selectFlowApplyInfoById(flowApplyInfo.getId());
            if (!isCreatedByCurrentUser(persisted))
            {
                return AjaxResult.error("申请不存在或无权修改");
            }
            // 这些字段属于记录归属/生命周期元数据，不能由请求体重新指定。
            flowApplyInfo.setCreateBy(persisted.getCreateBy());
            flowApplyInfo.setCreateTime(persisted.getCreateTime());
            flowApplyInfo.setEpsId(persisted.getEpsId());
            flowApplyInfo.setDelFlag(persisted.getDelFlag());
            flowApplyInfo.setUpdateBy(userId);
            flowApplyInfo.setUpdateTime(curDate);
            if (flowApplyInfoMapper.updateFlowApplyInfoForOwner(flowApplyInfo) == 0)
            {
                return AjaxResult.error("申请不存在或无权修改");
            }
        }
        else
        {
            // 新增
            flowApplyInfo.setId(StringUtils.getUUID()); // 主键
            flowApplyInfo.setDelFlag("0");
            flowApplyInfo.setEpsId(SecurityUtils.getEpsId()); // 当前人所在的部门
            flowApplyInfo.setCreateBy(userId); // 创建人
            flowApplyInfo.setCreateTime(curDate); // 创建时间
            flowApplyInfo.setUpdateBy(userId); // 更新人
            flowApplyInfo.setUpdateTime(curDate); // 更新时间
            flowApplyInfoMapper.insertFlowApplyInfo(flowApplyInfo);
        }
        return AjaxResult.success("操作成功！",flowApplyInfo.getId());
    }


    /**
     * 批量删除我的申请
     * 
     * @param ids 需要删除的我的申请ID
     * @return 结果
     */
    @Override
    @Transactional(rollbackFor = Exception.class)
    public AjaxResult deleteFlowApplyInfoByIds(String[] ids)
    {
        if (ids == null || ids.length == 0)
        {
            return AjaxResult.error("请选择要删除的申请");
        }
        Long userId = SecurityUtils.getUserId();
        Set<String> uniqueIds = new LinkedHashSet<String>(Arrays.asList(ids));
        if (uniqueIds.contains(null) || uniqueIds.contains(""))
        {
            return AjaxResult.error("申请不存在或无权删除");
        }
        for (String id : uniqueIds)
        {
            FlowApplyInfo persisted = flowApplyInfoMapper.selectFlowApplyInfoById(id);
            if (!isCreatedByCurrentUser(persisted))
            {
                return AjaxResult.error("申请不存在或无权删除");
            }
        }
        int count = flowApplyInfoMapper.deleteFlowApplyInfoByIdsForOwner(
                uniqueIds.toArray(new String[uniqueIds.size()]), userId);
        if (count != uniqueIds.size())
        {
            // Force rollback if ownership/state changed between validation and the guarded DELETE.
            throw new IllegalStateException("申请归属已变化，删除操作已回滚");
        }
        return AjaxResult.success(count);
    }

    /**
     * 删除我的申请信息
     * 
     * @param id 我的申请ID
     * @return 结果
     */
    @Override
    public AjaxResult deleteFlowApplyInfoById(String id)
    {
        Long userId = SecurityUtils.getUserId();
        FlowApplyInfo persisted = flowApplyInfoMapper.selectFlowApplyInfoById(id);
        if (!isCreatedByCurrentUser(persisted))
        {
            return AjaxResult.error("申请不存在或无权删除");
        }
        int count = flowApplyInfoMapper.deleteFlowApplyInfoByIdForOwner(id, userId);
        if (count == 0)
        {
            return AjaxResult.error("申请不存在或无权删除");
        }
        return AjaxResult.success(count);
    }

    /**
     * 新增或者修改我的申请
     *
     * @param flowApplyInfo 我的申请
     * @return 结果
     */
    @Override
    public String saveFlowApplyInfoNew(FlowApplyInfo flowApplyInfo){

        Long userId = SecurityUtils.getUserId();
        java.sql.Timestamp curDate = DateUtils.getTimestamp();

        // Existing rows are resolved by ID first, otherwise by business ID; both paths enforce persisted ownership.
        FlowApplyInfo persisted = null;
        if (StringUtils.isNotEmpty(flowApplyInfo.getId()))
        {
            persisted = flowApplyInfoMapper.selectFlowApplyInfoById(flowApplyInfo.getId());
        }
        else
        {
            FlowApplyInfo query = new FlowApplyInfo();
            query.setBillOid(flowApplyInfo.getBillOid());
            List<FlowApplyInfo> queryList = this.selectFlowApplyInfoList(query);
            if (!queryList.isEmpty())
            {
                persisted = queryList.get(0);
            }
        }

        if (persisted != null)
        {
            if (!isCreatedByCurrentUser(persisted))
            {
                throw new IllegalStateException("申请不存在或无权修改");
            }
            flowApplyInfo.setId(persisted.getId());
            flowApplyInfo.setCreateBy(persisted.getCreateBy());
            flowApplyInfo.setCreateTime(persisted.getCreateTime());
            flowApplyInfo.setEpsId(persisted.getEpsId());
            flowApplyInfo.setDelFlag(persisted.getDelFlag());
            flowApplyInfo.setUpdateBy(userId);
            flowApplyInfo.setUpdateTime(curDate);
            if (flowApplyInfoMapper.updateFlowApplyInfoForOwner(flowApplyInfo) == 0)
            {
                throw new IllegalStateException("申请归属已变化，更新操作已拒绝");
            }
        }
        else
        {
            flowApplyInfo.setId(StringUtils.getUUID());
            flowApplyInfo.setDelFlag("0");
            flowApplyInfo.setEpsId(SecurityUtils.getEpsId());
            flowApplyInfo.setCreateBy(userId);
            flowApplyInfo.setCreateTime(curDate);
            flowApplyInfo.setUpdateBy(userId);
            flowApplyInfo.setUpdateTime(curDate);
            flowApplyInfoMapper.insertFlowApplyInfo(flowApplyInfo);
        }
        return flowApplyInfo.getId();
    }

    /**
     * 根据业务id查询对应的信息
     * @param billId
     * @return
     */
    @Override
    public FlowApplyInfo selectByBillId(String billId) {
        return flowApplyInfoMapper.selectByBillId(billId);
    }

}
