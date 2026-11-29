package com.ruoyi.web.controller.flow;

import com.ruoyi.common.annotation.Log;
import com.ruoyi.common.core.controller.BaseController;
import com.ruoyi.common.core.domain.AjaxResult;
import com.ruoyi.common.core.page.TableDataInfo;
import com.ruoyi.common.enums.BusinessType;
import com.ruoyi.common.utils.SecurityUtils;
import org.springframework.security.access.prepost.PreAuthorize;
import com.ruoyi.common.utils.poi.ExcelUtil;
import com.ruoyi.flow.domain.FlowMessageDispose;
import com.ruoyi.flow.service.IFlowMessageDisposeService;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.web.bind.annotation.*;

import java.util.List;

/**
 * 系统消息处理人Controller
 * 
 * @author ruoyi
 * @date 2021-05-07
 */
@RestController
@RequestMapping("/flow/messagedispose")
public class FlowMessageDisposeController extends BaseController
{
    @Autowired
    private IFlowMessageDisposeService flowMessageDisposeService;

    /**
     * 查询系统消息处理人列表
     */
    @PreAuthorize("@ss.hasPermi('flow:messageinfo:query') or @ss.hasPermi('flow:messageinfo:list')")
    @GetMapping("/list")
    public TableDataInfo list(FlowMessageDispose flowMessageDispose)
    {
        startPage();
        enforceRecipientScope(flowMessageDispose, SecurityUtils.getUserId(),
                SecurityUtils.hasPermi("flow:messageinfo:list"));
        List<FlowMessageDispose> list = flowMessageDisposeService.selectFlowMessageDisposeList(flowMessageDispose);
        return getDataTable(list);
    }

    /**
     * 导出系统消息处理人列表
     */
    @PreAuthorize("@ss.hasPermi('flow:messageinfo:query') or @ss.hasPermi('flow:messageinfo:list')")
    @Log(title = "系统消息处理人", businessType = BusinessType.EXPORT)
    @GetMapping("/export")
    public AjaxResult export(FlowMessageDispose flowMessageDispose)
    {
        enforceRecipientScope(flowMessageDispose, SecurityUtils.getUserId(),
                SecurityUtils.hasPermi("flow:messageinfo:list"));
        List<FlowMessageDispose> list = flowMessageDisposeService.selectFlowMessageDisposeList(flowMessageDispose);
        ExcelUtil<FlowMessageDispose> util = new ExcelUtil<FlowMessageDispose>(FlowMessageDispose.class);
        return util.exportExcel(list, "系统消息处理人数据");
    }

    /**
     * 获取系统消息处理人详细信息
     */
    @PreAuthorize("@ss.hasPermi('flow:messageinfo:query') or @ss.hasPermi('flow:messageinfo:list')")
    @GetMapping(value = "/{id}")
    public AjaxResult getInfo(@PathVariable("id") String id)
    {
        FlowMessageDispose dispose = getAccessibleDispose(id);
        if (dispose == null)
        {
            return AjaxResult.error("消息处理记录不存在或无权查看");
        }
        return AjaxResult.success(dispose);
    }

    /**
     * 新增系统消息处理人
     */
    // @PreAuthorize("@ss.hasPermi('flow:messagedispose:add')")
    @Log(title = "系统消息处理人", businessType = BusinessType.INSERT)
    @PostMapping
    public AjaxResult add(@RequestBody FlowMessageDispose flowMessageDispose)
    {
        return flowMessageDisposeService.saveFlowMessageDispose(flowMessageDispose);
    }

    /**
     * 修改系统消息处理人
     */
    // @PreAuthorize("@ss.hasPermi('flow:messagedispose:edit')")
    @Log(title = "系统消息处理人", businessType = BusinessType.UPDATE)
    @PutMapping
    public AjaxResult edit(@RequestBody FlowMessageDispose flowMessageDispose)
    {
        return flowMessageDisposeService.saveFlowMessageDispose(flowMessageDispose);
    }

    /**
     * 删除系统消息处理人
     */
    @PreAuthorize("@ss.hasPermi('flow:messageinfo:list')")
    @Log(title = "系统消息处理人", businessType = BusinessType.DELETE)
	@DeleteMapping("/{ids}")
    public AjaxResult remove(@PathVariable String[] ids)
    {
        return flowMessageDisposeService.deleteFlowMessageDisposeByIds(ids);
    }


    /**
     * 删除消息 -- 自己
     * @param mid
     * @return
     */
    @PreAuthorize("@ss.hasPermi('flow:messageinfo:query') or @ss.hasPermi('flow:messageinfo:list')")
    @DeleteMapping("/delmes/{mid}")
    public AjaxResult removeFlowMessage(@PathVariable("mid") String mid)
    {
        return flowMessageDisposeService.removeFlowMessage(mid, SecurityUtils.getUserId()+"");
    }

    /**
     * 设置已读 -自己
     * @param mid
     * @return
     */
    @PreAuthorize("@ss.hasPermi('flow:messageinfo:query') or @ss.hasPermi('flow:messageinfo:list')")
    @DeleteMapping("/szzdmes/{mid}")
    public AjaxResult szzdFlowMessage(@PathVariable("mid") String mid)
    {
        return flowMessageDisposeService.saveSzzdFlowMessage(mid, SecurityUtils.getUserId()+"");
    }



    /**
     * Restrict generic disposition list/export access to current-user rows unless the caller has global message-list permission.
     */
    static void enforceRecipientScope(FlowMessageDispose query, Long currentUserId, boolean canListAll)
    {
        query.setDelFlag("0");
        if (!canListAll)
        {
            query.setBussId(String.valueOf(currentUserId));
        }
    }

    /**
     * Resolve a disposition only for the current user or for a user with global message-list permission.
     */
    private FlowMessageDispose getAccessibleDispose(String id)
    {
        FlowMessageDispose dispose = flowMessageDisposeService.selectFlowMessageDisposeByIdForCurrentUser(id);
        if (dispose == null && SecurityUtils.hasPermi("flow:messageinfo:list"))
        {
            dispose = flowMessageDisposeService.selectFlowMessageDisposeById(id);
            if (dispose != null && !"0".equals(dispose.getDelFlag()))
            {
                dispose = null;
            }
        }
        return dispose;
    }
}
}
