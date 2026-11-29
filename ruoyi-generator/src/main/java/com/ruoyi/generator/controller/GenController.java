package com.ruoyi.generator.controller;

import com.ruoyi.common.annotation.Log;
import com.ruoyi.common.constant.Constants;
import com.ruoyi.common.core.controller.BaseController;
import com.ruoyi.common.core.domain.AjaxResult;
import com.ruoyi.common.core.page.TableDataInfo;
import com.ruoyi.common.core.text.Convert;
import com.ruoyi.common.enums.BusinessType;
import com.ruoyi.common.utils.StringUtils;
import com.ruoyi.generator.domain.GenTable;
import com.ruoyi.generator.domain.GenTableColumn;
import com.ruoyi.generator.service.IGenTableColumnService;
import com.ruoyi.generator.service.IGenTableService;
import org.apache.commons.collections4.CollectionUtils;
import org.apache.commons.io.IOUtils;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.security.access.prepost.PreAuthorize;
import org.springframework.validation.annotation.Validated;
import org.springframework.web.bind.annotation.*;

import javax.servlet.http.HttpServletResponse;
import java.io.IOException;
import java.util.HashMap;
import java.util.List;
import java.util.Map;
import java.util.stream.Collectors;

/**
 * 代码生成元数据导入、配置维护、预览和文件生成入口。
 *
 * <p>列表、字段配置、预览、生成和编辑接口均通过方法级权限注解限制访问；新增辅助接口时
 * 应按实际数据敏感度继续设置对应的 tool:gen 权限。</p>
 *
 * @author ruoyi
 */
@RestController
@RequestMapping("/tool/gen")
public class GenController extends BaseController
{
    @Autowired
    private IGenTableService genTableService;

    @Autowired
    private IGenTableColumnService genTableColumnService;

    /**
     * 查询代码生成列表
     */
    @PreAuthorize("@ss.hasPermi('tool:gen:list')")
    @GetMapping("/list")
    public TableDataInfo genList(GenTable genTable)
    {
        startPage();
        List<GenTable> list = genTableService.selectGenTableList(genTable);
        return getDataTable(list);
    }

    /**
     * 查询代码生成元数据列表。
     *
     * <p>当前方法未声明方法级 @PreAuthorize；访问仍受 SecurityConfig 的全局认证要求约束，
     * 但不会在此方法上执行 tool:gen:list 权限判断。</p>
     *
     * @param genTable 查询条件
     * @return 代码生成元数据列表
     */
    @PreAuthorize("@ss.hasPermi('tool:gen:list')")
    @GetMapping("/all/list")
    public AjaxResult getAllGenerateTableList(GenTable genTable) {
        List<GenTable> list = genTableService.selectGenTableList(genTable);
        return AjaxResult.success(list);
    }

    /**
     * 修改代码生成业务
     */
    @PreAuthorize("@ss.hasPermi('tool:gen:query')")
    @GetMapping(value = "/{talbleId}")
    public AjaxResult getInfo(@PathVariable Long talbleId)
    {
        GenTable table = genTableService.selectGenTableById(talbleId);
        List<GenTable> tables = genTableService.selectGenTableAll();
        List<GenTableColumn> list = genTableColumnService.selectGenTableColumnListByTableId(talbleId);
        if (CollectionUtils.isNotEmpty(list)) {
            list.forEach(data -> {

                // 查询条件
                if (StringUtils.isNotEmpty(data.getDialogSearchColumnIds())) {
                    List<GenTableColumn> columnList = genTableColumnService.selectGenTableColumnListByTableColumnIds(data.getDialogSearchColumnIds());
                    if (CollectionUtils.isNotEmpty(columnList)) {
                        List<String> columnNameList = columnList.stream().map(GenTableColumn::getColumnName).collect(Collectors.toList());
                        data.setDialogSearchColumnNames(StringUtils.join(columnNameList, Constants.CHAR_COMMA));
                    }
                }

                // 列表字段
                if (StringUtils.isNotEmpty(data.getDialogListColumnIds())) {
                    List<GenTableColumn> columnList = genTableColumnService.selectGenTableColumnListByTableColumnIds(data.getDialogListColumnIds());
                    if (CollectionUtils.isNotEmpty(columnList)) {
                        List<String> columnNameList = columnList.stream().map(GenTableColumn::getColumnName).collect(Collectors.toList());
                        data.setDialogListColumnNames(StringUtils.join(columnNameList, Constants.CHAR_COMMA));
                    }
                }
            });
        }

        Map<String, Object> map = new HashMap<String, Object>();
        map.put("info", table);
        map.put("rows", list);
        map.put("tables", tables);
        return AjaxResult.success(map);
    }

    /**
     * 查询数据库列表
     */
    @PreAuthorize("@ss.hasPermi('tool:gen:list')")
    @GetMapping("/db/list")
    public TableDataInfo dataList(GenTable genTable)
    {
        startPage();
        List<GenTable> list = genTableService.selectDbTableList(genTable);
        return getDataTable(list);
    }

    /**
     * 查询数据表字段列表
     */
    @PreAuthorize("@ss.hasPermi('tool:gen:list')")
    @GetMapping(value = "/column/{talbleId}")
    public TableDataInfo columnList(@PathVariable("talbleId") Long tableId)
    {
        TableDataInfo dataInfo = new TableDataInfo();
        List<GenTableColumn> list = genTableColumnService.selectGenTableColumnListByTableId(tableId);
        dataInfo.setRows(list);
        dataInfo.setTotal(list.size());
        return dataInfo;
    }

    /**
     * 分页查询代码生成列配置。
     *
     * <p>当前方法未声明方法级 @PreAuthorize；若字段配置需要 tool:gen:list 等细粒度授权，
     * 应在安全整改中单独评估。</p>
     *
     * @param genTableColumn 列查询条件
     * @return 分页字段列表
     */
    @PreAuthorize("@ss.hasPermi('tool:gen:list')")
    @PostMapping(value = "/getColumnList")
    public TableDataInfo getColumnList(@RequestBody GenTableColumn genTableColumn) {
        startPage();
        List<GenTableColumn> list = genTableColumnService.selectGenTableColumnList(genTableColumn);
        return getDataTable(list);
    }

    /**
     * 查询代码生成列配置。
     *
     * <p>当前方法未声明方法级 @PreAuthorize；不会在此方法上执行 tool:gen:list 权限判断。</p>
     *
     * @param genTableColumn 列查询条件
     * @return 字段列表
     */
    @PreAuthorize("@ss.hasPermi('tool:gen:list')")
    @PostMapping(value = "/getAllColumnList")
    public AjaxResult getAllColumnList(@RequestBody GenTableColumn genTableColumn) {
        List<GenTableColumn> list = genTableColumnService.selectGenTableColumnList(genTableColumn);
        return AjaxResult.success(list);
    }

    /**
     * 导入选定的数据库表结构。
     *
     * <p>当前入口使用 tool:gen:list 权限标识，而不是独立的导入权限标识。</p>
     */
    @PreAuthorize("@ss.hasPermi('tool:gen:list')")
    @Log(title = "代码生成", businessType = BusinessType.IMPORT)
    @PostMapping("/importTable")
    public AjaxResult importTableSave(String tables)
    {
        String[] tableNames = Convert.toStrArray(tables);
        // 查询表信息
        List<GenTable> tableList = genTableService.selectDbTableListByNames(tableNames);
        genTableService.importGenTable(tableList);
        return AjaxResult.success();
    }

    /**
     * 修改保存代码生成业务
     */
    @PreAuthorize("@ss.hasPermi('tool:gen:edit')")
    @Log(title = "代码生成", businessType = BusinessType.UPDATE)
    @PutMapping
    public AjaxResult editSave(@Validated @RequestBody GenTable genTable)
    {
        genTableService.validateEdit(genTable);
        genTableService.updateGenTable(genTable);
        return AjaxResult.success();
    }

    /**
     * 删除代码生成
     */
    @PreAuthorize("@ss.hasPermi('tool:gen:remove')")
    @Log(title = "代码生成", businessType = BusinessType.DELETE)
    @DeleteMapping("/{tableIds}")
    public AjaxResult remove(@PathVariable Long[] tableIds)
    {
        genTableService.deleteGenTableByIds(tableIds);
        return AjaxResult.success();
    }

    /**
     * 预览代码
     */
    @PreAuthorize("@ss.hasPermi('tool:gen:preview')")
    @GetMapping("/preview/{tableId}")
    public AjaxResult preview(@PathVariable("tableId") Long tableId) throws IOException
    {
        Map<String, String> dataMap = genTableService.previewCode(tableId);
        return AjaxResult.success(dataMap);
    }

    /**
     * 生成代码（下载方式）
     */
    @PreAuthorize("@ss.hasPermi('tool:gen:code')")
    @Log(title = "代码生成", businessType = BusinessType.GENCODE)
    @GetMapping("/download/{tableName}")
    public void download(HttpServletResponse response, @PathVariable("tableName") String tableName) throws IOException
    {
        byte[] data = genTableService.downloadCode(tableName);
        genCode(response, data);
    }

    /**
     * 生成代码（自定义路径）
     */
    @PreAuthorize("@ss.hasPermi('tool:gen:code')")
    @Log(title = "代码生成", businessType = BusinessType.GENCODE)
    @GetMapping("/genCode/{tableName}")
    public AjaxResult genCode(@PathVariable("tableName") String tableName)
    {
        genTableService.generatorCode(tableName);
        return AjaxResult.success();
    }

    /**
     * 同步数据库
     */
    @PreAuthorize("@ss.hasPermi('tool:gen:edit')")
    @Log(title = "代码生成", businessType = BusinessType.UPDATE)
    @GetMapping("/synchDb/{tableName}")
    public AjaxResult synchDb(@PathVariable("tableName") String tableName)
    {
        genTableService.synchDb(tableName);
        return AjaxResult.success();
    }

    /**
     * 批量生成代码
     */
    @PreAuthorize("@ss.hasPermi('tool:gen:code')")
    @Log(title = "代码生成", businessType = BusinessType.GENCODE)
    @GetMapping("/batchGenCode")
    public void batchGenCode(HttpServletResponse response, String tables) throws IOException
    {
        String[] tableNames = Convert.toStrArray(tables);
        byte[] data = genTableService.downloadCode(tableNames);
        genCode(response, data);
    }

    /**
     * 生成zip文件
     */
    private void genCode(HttpServletResponse response, byte[] data) throws IOException
    {
        response.reset();
        response.addHeader("Access-Control-Allow-Origin", "*");
        response.addHeader("Access-Control-Expose-Headers", "Content-Disposition");
        response.setHeader("Content-Disposition", "attachment; filename=\"ruoyi.zip\"");
        response.addHeader("Content-Length", "" + data.length);
        response.setContentType("application/octet-stream; charset=UTF-8");
        IOUtils.write(data, response.getOutputStream());
    }
}