package com.ruoyi.base.elasticsearch.service;

import co.elastic.clients.elasticsearch.ElasticsearchClient;
import co.elastic.clients.elasticsearch._types.SortOrder;
import co.elastic.clients.elasticsearch._types.query_dsl.Query;
import co.elastic.clients.elasticsearch.core.BulkRequest;
import co.elastic.clients.elasticsearch.core.BulkResponse;
import co.elastic.clients.elasticsearch.core.SearchResponse;
import co.elastic.clients.elasticsearch.core.bulk.BulkOperation;
import co.elastic.clients.elasticsearch.core.search.Hit;
import com.ruoyi.base.domain.OdsRtSzdnSnapshotFlowAddcode;
import com.ruoyi.base.elasticsearch.document.SnapshotFlowDocument;
import com.ruoyi.common.core.page.TableDataInfo;
import com.ruoyi.common.utils.CommonUtil;
import lombok.extern.slf4j.Slf4j;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.stereotype.Service;

import java.util.ArrayList;
import java.util.List;

/**
 * Elasticsearch门架抓拍流水服务
 * <p>
 * 用途：提供门架流水数据的ES索引、搜索、批量操作等功能
 * 查询支持：
 * 1. 车牌号：全模糊查询（wildcard）
 * 2. 抓拍时间：范围查询（range）
 * 3. 路段编号/管理中心编号/门架编号：等值查询（term）
 * </p>
 *
 * @author ruoyi
 */
@Slf4j
@Service
public class SnapshotFlowElasticsearchService {

    @Autowired
    private ElasticsearchClient elasticsearchClient;

    /** ES索引名称 */
    @Value("${elasticsearch.index:snapshot-flow}")
    private String indexName;

    /**
     * 保存或更新单条文档到ES
     * <p>
     * 用途：新增或更新单条门架流水记录
     * 使用bigId作为文档ID，实现幂等性
     *
     * @param document ES文档对象
     * @return true=保存成功；false=保存失败
     */
    public boolean saveOrUpdate(SnapshotFlowDocument document) {
        try {
            elasticsearchClient.index(i -> i
                    .index(indexName)
                    .id(document.getBigId())
                    .document(document));
            return true;
        } catch (Exception e) {
            log.error("ES保存文档失败: {}", document.getBigId(), e);
            return false;
        }
    }

    /**
     * 批量保存文档到ES
     * <p>
     * 用途：批量新增或更新门架流水记录，提高性能
     * 使用Bulk API批量提交，减少网络开销
     *
     * @param documents ES文档列表
     * @return true=全部成功；false=部分失败
     */
    public boolean batchSave(List<SnapshotFlowDocument> documents) {
        if (documents == null || documents.isEmpty()) {
            return true;
        }
        try {
            List<BulkOperation> operations = new ArrayList<>(documents.size());
            for (SnapshotFlowDocument doc : documents) {
                operations.add(BulkOperation.of(op -> op.index(idx -> idx
                        .index(indexName)
                        .id(doc.getBigId())
                        .document(doc))));
            }
            BulkResponse bulkResponse = elasticsearchClient.bulk(BulkRequest.of(b -> b.operations(operations)));
            return !bulkResponse.errors();
        } catch (Exception e) {
            log.error("ES批量保存文档失败", e);
            return false;
        }
    }

    /**
     * 分页查询ES
     * <p>
     * 用途：根据查询条件从ES中检索门架流水数据
     * 查询条件组合：
     * - platenumber：模糊查询（*xxx*）
     * - sectioncode/orgcode/gantrycode：精确匹配
     * - applyTime1/applyTime2：时间范围
     *
     * @param queryParam 查询参数
     * @return 分页结果，包含数据列表和总数
     */
    public TableDataInfo searchPage(OdsRtSzdnSnapshotFlowAddcode queryParam) {
        TableDataInfo tableDataInfo = new TableDataInfo();
        try {
            List<Query> mustQueries = new ArrayList<>();
            if (CommonUtil.isNotBlank(queryParam.getPlatenumber())) {
                mustQueries.add(Query.of(q -> q.wildcard(w -> w
                        .field("platenumber")
                        .value("*" + queryParam.getPlatenumber() + "*"))));
            }
            if (CommonUtil.isNotBlank(queryParam.getSectioncode())) {
                mustQueries.add(Query.of(q -> q.term(t -> t
                        .field("sectioncode")
                        .value(queryParam.getSectioncode()))));
            }
            if (CommonUtil.isNotBlank(queryParam.getOrgcode())) {
                mustQueries.add(Query.of(q -> q.term(t -> t
                        .field("orgcode")
                        .value(queryParam.getOrgcode()))));
            }
            if (CommonUtil.isNotBlank(queryParam.getGantrycode())) {
                mustQueries.add(Query.of(q -> q.term(t -> t
                        .field("gantrycode")
                        .value(queryParam.getGantrycode()))));
            }
            if (CommonUtil.isNotBlank(queryParam.getApplyTime1()) && CommonUtil.isNotBlank(queryParam.getApplyTime2())) {
                mustQueries.add(Query.of(q -> q.range(r -> r.date(d -> d
                        .field("snapshottime")
                        .gte(queryParam.getApplyTime1())
                        .lte(queryParam.getApplyTime2())))));
            }

            final Query query;
            if (mustQueries.isEmpty()) {
                query = Query.of(q -> q.matchAll(m -> m));
            } else {
                query = Query.of(q -> q.bool(b -> b.must(mustQueries)));
            }

            int pageNum = queryParam.getPageNum() != null ? queryParam.getPageNum() : 1;
            int pageSize = queryParam.getPageSize() != null ? queryParam.getPageSize() : 10;
            final int from = (pageNum - 1) * pageSize;
            final int size = pageSize;

            SearchResponse<OdsRtSzdnSnapshotFlowAddcode> response = elasticsearchClient.search(s -> s
                    .index(indexName)
                    .query(query)
                    .sort(so -> so.field(f -> f.field("snapshottime").order(SortOrder.Desc)))
                    .from(from)
                    .size(size), OdsRtSzdnSnapshotFlowAddcode.class);

            List<OdsRtSzdnSnapshotFlowAddcode> list = new ArrayList<>();
            for (Hit<OdsRtSzdnSnapshotFlowAddcode> hit : response.hits().hits()) {
                if (hit.source() != null) {
                    list.add(hit.source());
                }
            }

            tableDataInfo.setRows(list);
            tableDataInfo.setTotal(response.hits().total() != null
                    ? response.hits().total().value() : list.size());
            tableDataInfo.setCode(200);
            tableDataInfo.setMsg("查询成功");

        } catch (Exception e) {
            log.error("ES查询失败", e);
            throw new RuntimeException("ES查询失败", e);
        }
        return tableDataInfo;
    }

    /**
     * 检测ES服务是否可用
     * <p>
     * 用途：在查询前检测ES健康状态，决定是否降级到MySQL
     *
     * @return true=ES可用；false=ES不可用
     */
    public boolean isAvailable() {
        try {
            return elasticsearchClient.ping().value();
        } catch (Exception e) {
            log.error("ES连接检测失败", e);
            return false;
        }
    }
}
