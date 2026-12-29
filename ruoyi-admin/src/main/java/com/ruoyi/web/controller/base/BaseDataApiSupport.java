package com.ruoyi.web.controller.base;

import com.ruoyi.common.constant.HttpStatus;
import com.ruoyi.common.core.page.PageDomain;
import com.ruoyi.common.core.page.TableDataInfo;
import com.ruoyi.common.core.page.TableSupport;
import com.ruoyi.integration.api.ApiPageResult;
import com.ruoyi.integration.api.TrafficApiClient;

import java.util.List;

/**
 * 基础数据直接查询 API 的辅助方法。
 */
final class BaseDataApiSupport {

    private static final int MAX_EXPORT_PAGE_SIZE = 10000;

    private BaseDataApiSupport() {
    }

    static <T> TableDataInfo page(TrafficApiClient client, String endpoint, Object query, Class<T> rowType) {
        PageDomain pageDomain = TableSupport.buildPageRequest();
        int pageNum = pageDomain.getPageNum() == null ? 1 : pageDomain.getPageNum();
        int pageSize = pageDomain.getPageSize() == null ? 10 : pageDomain.getPageSize();
        ApiPageResult<T> result = client.basePage(endpoint, query, pageNum, pageSize, rowType);
        return toTable(result.getRows(), result.getTotal());
    }

    static <T> List<T> all(TrafficApiClient client, String endpoint, Object query, Class<T> rowType) {
        return client.basePage(endpoint, query, 1, MAX_EXPORT_PAGE_SIZE, rowType).getRows();
    }

    static TableDataInfo toTable(List<?> rows, long total) {
        TableDataInfo table = new TableDataInfo();
        table.setCode(HttpStatus.SUCCESS);
        table.setMsg("查询成功");
        table.setRows(rows);
        table.setTotal(total);
        return table;
    }
}
