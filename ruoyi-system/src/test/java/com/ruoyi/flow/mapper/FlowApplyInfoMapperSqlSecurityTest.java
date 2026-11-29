package com.ruoyi.flow.mapper;

import com.ruoyi.flow.domain.FlowApplyInfo;
import org.apache.ibatis.builder.xml.XMLMapperBuilder;
import org.apache.ibatis.mapping.BoundSql;
import org.apache.ibatis.session.Configuration;
import org.junit.jupiter.api.Test;

import java.io.InputStream;
import java.util.Arrays;
import java.util.HashMap;
import java.util.Map;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertTrue;

/**
 * Verifies that owner-constrained mapper statements include creator predicates in the generated SQL.
 */
class FlowApplyInfoMapperSqlSecurityTest
{
    @Test
    void updateStatementIncludesIdCreatorAndActiveRowPredicates() throws Exception
    {
        Configuration configuration = loadConfiguration();
        FlowApplyInfo parameter = new FlowApplyInfo();
        parameter.setId("apply-1");
        parameter.setCreateBy(100L);
        parameter.setMsgTitle("updated");
        parameter.setUpdateBy(100L);

        BoundSql boundSql = configuration.getMappedStatement(
                "com.ruoyi.flow.mapper.FlowApplyInfoMapper.updateFlowApplyInfoForOwner")
                .getBoundSql(parameter);
        String sql = normalize(boundSql.getSql());

        assertTrue(sql.contains("where ID = ? and create_by = ? and del_flag = '0'"), sql);
        assertTrue(boundSql.getParameterMappings().stream()
                .anyMatch(mapping -> "id".equals(mapping.getProperty())));
        assertTrue(boundSql.getParameterMappings().stream()
                .anyMatch(mapping -> "createBy".equals(mapping.getProperty())));
    }

    @Test
    void singleDeleteStatementIncludesCreatorAndActiveRowPredicates() throws Exception
    {
        Configuration configuration = loadConfiguration();
        Map<String, Object> parameter = new HashMap<String, Object>();
        parameter.put("id", "apply-1");
        parameter.put("createBy", 100L);

        BoundSql boundSql = configuration.getMappedStatement(
                "com.ruoyi.flow.mapper.FlowApplyInfoMapper.deleteFlowApplyInfoByIdForOwner")
                .getBoundSql(parameter);
        String sql = normalize(boundSql.getSql());

        assertTrue(sql.contains("where ID = ? and create_by = ? and del_flag = '0'"), sql);
    }

    @Test
    void batchDeleteStatementIncludesCreatorAndActiveRowPredicates() throws Exception
    {
        Configuration configuration = loadConfiguration();
        Map<String, Object> parameter = new HashMap<String, Object>();
        parameter.put("ids", Arrays.asList("apply-1", "apply-2"));
        parameter.put("createBy", 100L);

        BoundSql boundSql = configuration.getMappedStatement(
                "com.ruoyi.flow.mapper.FlowApplyInfoMapper.deleteFlowApplyInfoByIdsForOwner")
                .getBoundSql(parameter);
        String sql = normalize(boundSql.getSql());

        assertTrue(sql.contains("where create_by = ? and del_flag = '0' and ID in"), sql);
        assertEquals(3, boundSql.getParameterMappings().size());
    }

    private Configuration loadConfiguration() throws Exception
    {
        Configuration configuration = new Configuration();
        configuration.getTypeAliasRegistry().registerAlias("FlowApplyInfo", FlowApplyInfo.class);
        String resource = "mapper/flow/FlowApplyInfoMapper.xml";
        InputStream input = getClass().getClassLoader().getResourceAsStream(resource);
        if (input == null)
        {
            throw new IllegalStateException("Missing MyBatis mapper resource: " + resource);
        }
        try (InputStream mapperXml = input)
        {
            XMLMapperBuilder parser = new XMLMapperBuilder(
                    mapperXml, configuration, resource, configuration.getSqlFragments());
            parser.parse();
        }
        return configuration;
    }

    private String normalize(String sql)
    {
        return sql.replaceAll("\\s+", " ").trim();
    }
}
