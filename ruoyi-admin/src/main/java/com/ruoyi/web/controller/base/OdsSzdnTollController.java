package com.ruoyi.web.controller.base;

import com.ruoyi.base.domain.OdsSzdnSection;
import com.ruoyi.base.domain.OdsSzdnToll;
import com.ruoyi.base.service.IOdsSzdnTollService;
import com.ruoyi.integration.api.TrafficApiClient;
import com.ruoyi.common.annotation.Log;
import com.ruoyi.common.constant.Constants;
import com.ruoyi.common.core.controller.BaseController;
import com.ruoyi.common.core.domain.AjaxResult;
import com.ruoyi.common.core.page.PageDomain;
import com.ruoyi.common.core.page.TableDataInfo;
import com.ruoyi.common.core.page.TableSupport;
import com.ruoyi.integration.api.ApiPageResult;
import com.ruoyi.common.core.redis.RedisCache;
import com.ruoyi.common.enums.BusinessType;
import com.ruoyi.common.utils.poi.ExcelUtil;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.security.access.prepost.PreAuthorize;
import org.springframework.web.bind.annotation.*;

import java.util.List;
import java.util.Map;
import java.util.stream.Collectors;

/**
 * 收费站基础信息Controller
 *
 * @author ruoyi
 * @date 2025-08-29
 */
@RestController
@RequestMapping("/base/toll")
public class OdsSzdnTollController extends BaseController {

    @Autowired
    private IOdsSzdnTollService odsSzdnTollService;

    @Autowired
    private TrafficApiClient trafficApiClient;

    @Autowired
    private RedisCache redisCache;

    @Autowired
    private com.ruoyi.manager.service.bigscreen.DictVersionService dictVersionService;

    /**
     * 查询收费站基础信息列表：菜单列表界面
     */
    @GetMapping("/list")
    public TableDataInfo list(OdsSzdnToll odsSzdnToll) {
        PageDomain pageDomain = TableSupport.buildPageRequest();
        int pageNum = pageDomain.getPageNum() == null ? 1 : pageDomain.getPageNum();
        int pageSize = pageDomain.getPageSize() == null ? 10 : pageDomain.getPageSize();
        ApiPageResult<OdsSzdnToll> result = trafficApiClient.basePage("/base/toll/list", odsSzdnToll, pageNum, pageSize, OdsSzdnToll.class);
        List<OdsSzdnSection> sectionList = BaseDataApiSupport.all(trafficApiClient, "/base/section/list", new OdsSzdnSection(), OdsSzdnSection.class);
        Map<String, String> sectionMap = sectionList.stream().collect(Collectors.toMap(OdsSzdnSection::getSectionCode, OdsSzdnSection::getSectionName, (k1, k2) -> k1));
        List<OdsSzdnToll> list = result.getRows();
        for (OdsSzdnToll toll : list) {
            toll.setSectionName(sectionMap.getOrDefault(toll.getSectionCode(), ""));
        }
        return BaseDataApiSupport.toTable(list, result.getTotal());
    }



    /**
     * 查询收费站基础信息列表：弹出界面窗口
     */
    @GetMapping("/listAll")
    public TableDataInfo listAll(OdsSzdnToll odsSzdnToll) {
        return BaseDataApiSupport.page(trafficApiClient, "/base/toll/list", odsSzdnToll, OdsSzdnToll.class);
    }

    /**
     * 导出收费站基础信息列表
     */
    @PreAuthorize("@ss.hasPermi('base:toll:export')")
    @Log(title = "收费站基础信息", businessType = BusinessType.EXPORT)
    @GetMapping("/export")
    public AjaxResult export(OdsSzdnToll odsSzdnToll) {
        List<OdsSzdnToll> list = BaseDataApiSupport.all(trafficApiClient, "/base/toll/list", odsSzdnToll, OdsSzdnToll.class);
        ExcelUtil<OdsSzdnToll> util = new ExcelUtil<OdsSzdnToll>(OdsSzdnToll.class);
        return util.exportExcel(list, "收费站基础信息数据");
    }

    /**
     * 获取收费站基础信息详细信息
     */
    @GetMapping(value = "/{id}")
    public AjaxResult getInfo(@PathVariable("id") String id) {
        return AjaxResult.success(trafficApiClient.flowDetail("/base/toll", id, OdsSzdnToll.class));
    }

    /**
     * 新增收费站基础信息
     */
    @PreAuthorize("@ss.hasPermi('base:toll:add')")
    @Log(title = "收费站基础信息", businessType = BusinessType.INSERT)
    @PostMapping
    public AjaxResult add(@RequestBody OdsSzdnToll odsSzdnToll) {
        return bumpAfter(odsSzdnTollService.saveOdsSzdnToll(odsSzdnToll));
    }

    /**
     * 修改收费站基础信息
     */
    @PreAuthorize("@ss.hasPermi('base:toll:edit')")
    @Log(title = "收费站基础信息", businessType = BusinessType.UPDATE)
    @PutMapping
    public AjaxResult edit(@RequestBody OdsSzdnToll odsSzdnToll) {
        return bumpAfter(odsSzdnTollService.saveOdsSzdnToll(odsSzdnToll));
    }

    /**
     * 删除收费站基础信息
     */
    @PreAuthorize("@ss.hasPermi('base:toll:remove')")
    @Log(title = "收费站基础信息", businessType = BusinessType.DELETE)
    @DeleteMapping("/{ids}")
    public AjaxResult remove(@PathVariable String[] ids) {
        return bumpAfter(odsSzdnTollService.deleteOdsSzdnTollByIds(ids));
    }

    private AjaxResult bumpAfter(AjaxResult result) {
        try {
            dictVersionService.bump(
                    com.ruoyi.manager.service.bigscreen.DictVersionService.TOLL);
        } catch (RuntimeException e) {
            logger.warn("[字典版本] 收费站主动失效失败 reason={}", e.getMessage());
        }
        return result;
    }

}
