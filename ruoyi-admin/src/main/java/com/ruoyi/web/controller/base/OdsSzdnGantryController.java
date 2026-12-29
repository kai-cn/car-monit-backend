package com.ruoyi.web.controller.base;

import java.io.OutputStream;
import java.util.*;
import java.util.stream.Collectors;

import cn.afterturn.easypoi.excel.ExcelExportUtil;
import cn.afterturn.easypoi.excel.entity.TemplateExportParams;
import com.ruoyi.base.domain.OdsSzdnSection;
import com.ruoyi.base.domain.OdsSzdnToll;
import com.ruoyi.base.domain.OdsYhglVBaseOrg;
import com.ruoyi.base.service.IOdsSzdnTollService;
import com.ruoyi.base.service.IOdsYhglVBaseOrgService;
import com.ruoyi.common.constant.Constants;
import com.ruoyi.common.core.redis.RedisCache;
import com.ruoyi.common.utils.CommonUtil;
import org.apache.poi.ss.usermodel.Workbook;
import org.springframework.security.access.prepost.PreAuthorize;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.PutMapping;
import org.springframework.web.bind.annotation.DeleteMapping;
import org.springframework.web.bind.annotation.PathVariable;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RestController;
import com.ruoyi.common.annotation.Log;
import com.ruoyi.common.core.controller.BaseController;
import com.ruoyi.common.core.domain.AjaxResult;
import com.ruoyi.common.enums.BusinessType;
import com.ruoyi.base.domain.OdsSzdnGantry;
import com.ruoyi.base.service.IOdsSzdnGantryService;
import com.ruoyi.integration.api.TrafficApiClient;
import com.ruoyi.common.core.page.PageDomain;
import com.ruoyi.common.core.page.TableDataInfo;
import com.ruoyi.common.core.page.TableSupport;
import com.ruoyi.integration.api.ApiPageResult;

import jakarta.servlet.http.HttpServletResponse;

/**
 * 门架信息Controller
 *
 * @author ruoyi
 * @date 2025-08-29
 */
@RestController
@RequestMapping("/base/gantry")
public class OdsSzdnGantryController extends BaseController {

    @Autowired
    private IOdsSzdnGantryService odsSzdnGantryService;
    @Autowired
    private TrafficApiClient trafficApiClient;
    @Autowired
    private RedisCache redisCache;
    @Autowired
    private IOdsSzdnTollService tollService;
    @Autowired
    private IOdsYhglVBaseOrgService baseOrgService;
    @Autowired
    private com.ruoyi.manager.service.bigscreen.DictVersionService dictVersionService;

    /**
     * 查询门架信息列表
     */
    @GetMapping("/list")
    public TableDataInfo list(OdsSzdnGantry odsSzdnGantry) {
        List<OdsSzdnSection> sectionList = BaseDataApiSupport.all(trafficApiClient, "/base/section/list", new OdsSzdnSection(), OdsSzdnSection.class);
        Map<String, String> roadMap = sectionList.stream().collect(Collectors.toMap(OdsSzdnSection::getRoadCode, OdsSzdnSection::getRoadName, (k1, k2) -> k1));
        Map<String, String> sectionMap = sectionList.stream().collect(Collectors.toMap(OdsSzdnSection::getSectionCode, OdsSzdnSection::getSectionName, (k1, k2) -> k1));
        PageDomain pageDomain = TableSupport.buildPageRequest();
        int pageNum = pageDomain.getPageNum() == null ? 1 : pageDomain.getPageNum();
        int pageSize = pageDomain.getPageSize() == null ? 10 : pageDomain.getPageSize();
        ApiPageResult<OdsSzdnGantry> result = trafficApiClient.basePage("/base/gantry/list", odsSzdnGantry, pageNum, pageSize, OdsSzdnGantry.class);
        List<OdsSzdnGantry> list = result.getRows();
        for (OdsSzdnGantry gantry : list) {
            gantry.setRoadName(roadMap.getOrDefault(gantry.getRoadCode(), ""));
            gantry.setSectionName(sectionMap.getOrDefault(gantry.getSectionCode(), ""));
        }
        return BaseDataApiSupport.toTable(list, result.getTotal());
    }

    /**
     * 查询门架信息列表:选择门架弹窗
     */
    @GetMapping("/listAll")
    public TableDataInfo listAll(OdsSzdnGantry odsSzdnGantry) {
        return BaseDataApiSupport.page(trafficApiClient, "/base/gantry/list", odsSzdnGantry, OdsSzdnGantry.class);
    }


    /**
     * 导出门架信息列表
     */
    @PreAuthorize("@ss.hasPermi('base:gantry:export')")
    @Log(title = "门架信息", businessType = BusinessType.EXPORT)
    @GetMapping("/export")
    public AjaxResult export(OdsSzdnGantry odsSzdnGantry, HttpServletResponse response) {
        List<OdsSzdnGantry> list = BaseDataApiSupport.all(trafficApiClient, "/base/gantry/list", odsSzdnGantry, OdsSzdnGantry.class);
        if(!list.isEmpty()) {
            List<OdsSzdnSection> sectionList = BaseDataApiSupport.all(trafficApiClient, "/base/section/list", new OdsSzdnSection(), OdsSzdnSection.class);
            Map<String, String> roadMap = sectionList.stream().collect(Collectors.toMap(OdsSzdnSection::getRoadCode, OdsSzdnSection::getRoadName, (k1, k2) -> k1));
            Map<String, String> sectionMap = sectionList.stream().collect(Collectors.toMap(OdsSzdnSection::getSectionCode, OdsSzdnSection::getSectionName, (k1, k2) -> k1));
            List<OdsSzdnToll> tollList = BaseDataApiSupport.all(trafficApiClient, "/base/toll/list", new OdsSzdnToll(), OdsSzdnToll.class);
            List<OdsYhglVBaseOrg> orgList = BaseDataApiSupport.all(trafficApiClient, "/base/org/list", new OdsYhglVBaseOrg(), OdsYhglVBaseOrg.class);
            Map<String, String> tollMap = tollList.stream().collect(Collectors.toMap(OdsSzdnToll::getTollCode, OdsSzdnToll::getTollName, (k1, k2) -> k1));
            Map<String, String> orgMap = orgList.stream().collect(Collectors.toMap(OdsYhglVBaseOrg::getOrgCode, OdsYhglVBaseOrg::getOrgName, (k1, k2) -> k1));
            // 一次性批量读取门架交易流水计数，避免逐门架 Redis GET（N+1）
            Map<String, Integer> gantryDataCountMap = new HashMap<>();
            List<String> dataKeys = new ArrayList<>(redisCache.scan(Constants.gantry_list_data + "*"));
            if (!dataKeys.isEmpty()) {
                List<Object> values = redisCache.redisTemplate.opsForValue().multiGet(dataKeys);
                if (values != null) {
                    for (int i = 0; i < dataKeys.size(); i++) {
                        Object v = values.get(i);
                        if (v == null) {
                            continue;
                        }
                        try {
                            int cnt = v instanceof Number ? ((Number) v).intValue() : Integer.parseInt(v.toString());
                            gantryDataCountMap.put(dataKeys.get(i).substring(Constants.gantry_list_data.length()), cnt);
                        } catch (NumberFormatException ignored) {
                            // 非计数值忽略
                        }
                    }
                }
            }
            for (OdsSzdnGantry gantry : list) {
                gantry.setRoadName(roadMap.getOrDefault(gantry.getRoadCode(), ""));
                gantry.setSectionName(sectionMap.getOrDefault(gantry.getSectionCode(), ""));
                gantry.setTollName(tollMap.getOrDefault(gantry.getTollCode(), ""));
                gantry.setOrgName(orgMap.getOrDefault(gantry.getOrgCode(), ""));
                gantry.setBoundaryGantryType("0".equals(gantry.getBoundaryGantryType()) ? "边界入口门架" : "边界出口门架");
                gantry.setIsVirtual("0".equals(gantry.getIsVirtual()) ? "否" : "是");
                gantry.setIsData("否");
                Integer intCountNum = gantryDataCountMap.get(CommonUtil.isNull(gantry.getGantryCode()));
                if (intCountNum != null && intCountNum > 0) {
                    gantry.setIsData("是");
                }
            }
            list = list.stream().sorted(Comparator.comparing(OdsSzdnGantry::getOrgCode).thenComparing(OdsSzdnGantry::getRoadCode).thenComparing(OdsSzdnGantry::getSectionCode)
                    .thenComparing(OdsSzdnGantry::getTollCode).thenComparing(OdsSzdnGantry::getGantryCode)).collect(Collectors.toList());
            Map<String, Object> map = new HashMap<>();
            map.put("entitylist", list);
            try {
                String url = "templates/export/gantry.xlsx";
                TemplateExportParams params = new TemplateExportParams(url);
                Workbook workbook = ExcelExportUtil.exportExcel(params, map);
                response.setContentType("application/octet-stream;charset=UTF-8");
                response.setHeader("Content-Disposition", "attachment");
                OutputStream outs = response.getOutputStream();
                workbook.write(outs);
                outs.flush();
                outs.close();
            } catch (Exception e) {
                e.printStackTrace();
            }
        }
        return null;
    }

    /**
     * 获取门架信息详细信息
     */
    @GetMapping(value = "/{id}")
    public AjaxResult getInfo(@PathVariable("id") String id) {
        return AjaxResult.success(trafficApiClient.flowDetail("/base/gantry", id, OdsSzdnGantry.class));
    }

    /**
     * 新增门架信息
     */
    @PreAuthorize("@ss.hasPermi('base:gantry:add')")
    @Log(title = "门架信息", businessType = BusinessType.INSERT)
    @PostMapping
    public AjaxResult add(@RequestBody OdsSzdnGantry odsSzdnGantry) {
        return bumpAfter(odsSzdnGantryService.saveOdsSzdnGantry(odsSzdnGantry));
    }

    /**
     * 修改门架信息
     */
    @PreAuthorize("@ss.hasPermi('base:gantry:edit')")
    @Log(title = "门架信息", businessType = BusinessType.UPDATE)
    @PutMapping
    public AjaxResult edit(@RequestBody OdsSzdnGantry odsSzdnGantry) {
        return bumpAfter(odsSzdnGantryService.saveOdsSzdnGantry(odsSzdnGantry));
    }

    /**
     * 删除门架信息
     */
    @PreAuthorize("@ss.hasPermi('base:gantry:remove')")
    @Log(title = "门架信息", businessType = BusinessType.DELETE)
    @DeleteMapping("/{ids}")
    public AjaxResult remove(@PathVariable String[] ids) {
        return bumpAfter(odsSzdnGantryService.deleteOdsSzdnGantryByIds(ids));
    }

    private AjaxResult bumpAfter(AjaxResult result) {
        try {
            dictVersionService.bump(
                    com.ruoyi.manager.service.bigscreen.DictVersionService.GANTRY);
        } catch (RuntimeException e) {
            logger.warn("[字典版本] 门架主动失效失败 reason={}", e.getMessage());
        }
        return result;
    }

}
