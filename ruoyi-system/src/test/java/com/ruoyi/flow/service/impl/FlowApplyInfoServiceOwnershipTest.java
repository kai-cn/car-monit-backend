package com.ruoyi.flow.service.impl;

import com.ruoyi.common.core.domain.AjaxResult;
import com.ruoyi.common.core.domain.entity.SysUser;
import com.ruoyi.common.core.domain.model.LoginUser;
import com.ruoyi.flow.domain.FlowApplyInfo;
import com.ruoyi.flow.mapper.FlowApplyInfoMapper;
import org.junit.jupiter.api.AfterEach;
import org.junit.jupiter.api.BeforeEach;
import org.junit.jupiter.api.Test;
import org.springframework.security.authentication.UsernamePasswordAuthenticationToken;
import org.springframework.security.core.context.SecurityContextHolder;

import java.lang.reflect.Field;
import java.sql.Timestamp;
import java.util.ArrayList;
import java.util.Collections;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertFalse;
import static org.junit.jupiter.api.Assertions.assertTrue;

/**
 * Verifies that flow applications can only be mutated by their persisted creator.
 */
class FlowApplyInfoServiceOwnershipTest
{
    private static final Long CURRENT_USER_ID = 100L;
    private static final Long OTHER_USER_ID = 200L;

    private InMemoryFlowApplyInfoMapper mapper;
    private FlowApplyInfoServiceImpl service;

    @BeforeEach
    void setUp() throws Exception
    {
        SysUser user = new SysUser();
        user.setUserId(CURRENT_USER_ID);
        user.setDeptId(10L);
        LoginUser loginUser = new LoginUser(user, Collections.<String>emptySet());
        SecurityContextHolder.getContext().setAuthentication(
                new UsernamePasswordAuthenticationToken(loginUser, null, Collections.emptyList()));

        mapper = new InMemoryFlowApplyInfoMapper();
        service = new FlowApplyInfoServiceImpl();
        Field mapperField = FlowApplyInfoServiceImpl.class.getDeclaredField("flowApplyInfoMapper");
        mapperField.setAccessible(true);
        mapperField.set(service, mapper);

        mapper.put(application("mine", CURRENT_USER_ID));
        mapper.put(application("theirs", OTHER_USER_ID));
        FlowApplyInfo mineByBill = application("mine-bill", CURRENT_USER_ID);
        mineByBill.setBillOid("bill-mine");
        mapper.put(mineByBill);
        FlowApplyInfo theirsByBill = application("theirs-bill", OTHER_USER_ID);
        theirsByBill.setBillOid("bill-theirs");
        mapper.put(theirsByBill);
    }

    @AfterEach
    void tearDown()
    {
        SecurityContextHolder.clearContext();
    }

    @Test
    void anotherUserCannotUpdateAnApplicationEvenWhenPayloadClaimsOwnership()
    {
        FlowApplyInfo request = new FlowApplyInfo();
        request.setId("theirs");
        request.setCreateBy(CURRENT_USER_ID);
        request.setMsgTitle("tampered");

        AjaxResult result = service.saveFlowApplyInfo(request);

        assertTrue(result.isError());
        assertEquals("original-theirs", mapper.rows.get("theirs").getMsgTitle());
        assertEquals(0, mapper.ownerUpdateCalls);
    }

    @Test
    void ownerCanUpdateWithoutChangingImmutableOwnershipMetadata()
    {
        FlowApplyInfo persisted = mapper.rows.get("mine");
        Timestamp originalCreateTime = persisted.getCreateTime();

        FlowApplyInfo request = new FlowApplyInfo();
        request.setId("mine");
        request.setCreateBy(OTHER_USER_ID);
        request.setEpsId(999L);
        request.setCreateTime(new Timestamp(1L));
        request.setDelFlag("1");
        request.setMsgTitle("updated-by-owner");

        AjaxResult result = service.saveFlowApplyInfo(request);

        assertTrue(result.isSuccess());
        FlowApplyInfo updated = mapper.rows.get("mine");
        assertEquals(CURRENT_USER_ID, updated.getCreateBy());
        assertEquals(10L, updated.getEpsId());
        assertEquals(originalCreateTime, updated.getCreateTime());
        assertEquals("0", updated.getDelFlag());
        assertEquals("updated-by-owner", updated.getMsgTitle());
        assertEquals(1, mapper.ownerUpdateCalls);
    }

    @Test
    void batchDeleteRejectsTheWholeRequestWhenAnyRecordBelongsToAnotherUser()
    {
        AjaxResult result = service.deleteFlowApplyInfoByIds(new String[] { "mine", "theirs" });

        assertTrue(result.isError());
        assertEquals("0", mapper.rows.get("mine").getDelFlag());
        assertEquals("0", mapper.rows.get("theirs").getDelFlag());
        assertEquals(0, mapper.ownerBatchDeleteCalls);
    }

    @Test
    void batchDeleteRemovesAllOwnedRecords()
    {
        FlowApplyInfo second = application("mine-2", CURRENT_USER_ID);
        mapper.put(second);

        AjaxResult result = service.deleteFlowApplyInfoByIds(new String[] { "mine", "mine-2" });

        assertTrue(result.isSuccess());
        assertEquals("1", mapper.rows.get("mine").getDelFlag());
        assertEquals("1", mapper.rows.get("mine-2").getDelFlag());
        assertEquals("0", mapper.rows.get("theirs").getDelFlag());
        assertEquals(1, mapper.ownerBatchDeleteCalls);
    }

    @Test
    void singleDeleteRejectsForeignRecord()
    {
        AjaxResult result = service.deleteFlowApplyInfoById("theirs");

        assertTrue(result.isError());
        assertEquals("0", mapper.rows.get("theirs").getDelFlag());
        assertEquals(0, mapper.ownerSingleDeleteCalls);
    }

    @Test
    void legacyUpsertRejectsAnExistingApplicationOwnedByAnotherUser()
    {
        FlowApplyInfo request = new FlowApplyInfo();
        request.setBillOid("bill-theirs");
        request.setMsgTitle("attacker-update");

        org.junit.jupiter.api.Assertions.assertThrows(IllegalStateException.class,
                () -> service.saveFlowApplyInfoNew(request));

        assertEquals("original-theirs-bill", mapper.rows.get("theirs-bill").getMsgTitle());
        assertEquals(0, mapper.ownerUpdateCalls);
    }

    @Test
    void ownershipCheckUsesPersistedCreator()
    {
        assertTrue(service.isCreatedByCurrentUser(mapper.rows.get("mine")));
        assertFalse(service.isCreatedByCurrentUser(mapper.rows.get("theirs")));
        assertFalse(service.isCreatedByCurrentUser(null));
        assertFalse(service.isCreatedByCurrentUser(application("no-creator", null)));
    }

    private static FlowApplyInfo application(String id, Long creator)
    {
        FlowApplyInfo info = new FlowApplyInfo();
        info.setId(id);
        info.setCreateBy(creator);
        info.setEpsId(10L);
        info.setCreateTime(new Timestamp(1000L));
        info.setUpdateTime(new Timestamp(1000L));
        info.setDelFlag("0");
        info.setMsgTitle("original-" + id);
        return info;
    }

    private static final class InMemoryFlowApplyInfoMapper implements FlowApplyInfoMapper
    {
        private final Map<String, FlowApplyInfo> rows = new LinkedHashMap<String, FlowApplyInfo>();
        private int ownerUpdateCalls;
        private int ownerSingleDeleteCalls;
        private int ownerBatchDeleteCalls;

        void put(FlowApplyInfo info)
        {
            rows.put(info.getId(), copy(info));
        }

        @Override
        public FlowApplyInfo selectFlowApplyInfoById(String id)
        {
            FlowApplyInfo value = rows.get(id);
            return value == null ? null : copy(value);
        }

        @Override
        public List<FlowApplyInfo> selectFlowApplyInfoList(FlowApplyInfo query)
        {
            List<FlowApplyInfo> result = new ArrayList<FlowApplyInfo>();
            for (FlowApplyInfo value : rows.values())
            {
                if (query.getId() != null && !query.getId().equals(value.getId()))
                {
                    continue;
                }
                if (query.getBillOid() != null && !query.getBillOid().equals(value.getBillOid()))
                {
                    continue;
                }
                if (query.getCreateBy() != null && !query.getCreateBy().equals(value.getCreateBy()))
                {
                    continue;
                }
                if (query.getDelFlag() == null || query.getDelFlag().equals(value.getDelFlag()))
                {
                    result.add(copy(value));
                }
            }
            return result;
        }

        @Override
        public int insertFlowApplyInfo(FlowApplyInfo info)
        {
            if (rows.containsKey(info.getId()))
            {
                return 0;
            }
            put(info);
            return 1;
        }

        @Override
        public int updateFlowApplyInfo(FlowApplyInfo info)
        {
            FlowApplyInfo existing = rows.get(info.getId());
            if (existing == null)
            {
                return 0;
            }
            applyChanges(existing, info);
            return 1;
        }

        @Override
        public int updateFlowApplyInfoForOwner(FlowApplyInfo info)
        {
            ownerUpdateCalls++;
            FlowApplyInfo existing = rows.get(info.getId());
            if (existing == null || !CURRENT_USER_ID.equals(existing.getCreateBy())
                    || !"0".equals(existing.getDelFlag()))
            {
                return 0;
            }
            applyMutableChanges(existing, info);
            return 1;
        }

        @Override
        public int deleteFlowApplyInfoById(String id)
        {
            FlowApplyInfo existing = rows.get(id);
            if (existing == null)
            {
                return 0;
            }
            existing.setDelFlag("1");
            return 1;
        }

        @Override
        public int deleteFlowApplyInfoByIds(String[] ids)
        {
            int count = 0;
            for (String id : ids)
            {
                count += deleteFlowApplyInfoById(id);
            }
            return count;
        }

        @Override
        public int deleteFlowApplyInfoByIdForOwner(String id, Long createBy)
        {
            ownerSingleDeleteCalls++;
            FlowApplyInfo existing = rows.get(id);
            if (existing == null || !createBy.equals(existing.getCreateBy())
                    || !"0".equals(existing.getDelFlag()))
            {
                return 0;
            }
            existing.setDelFlag("1");
            return 1;
        }

        @Override
        public int deleteFlowApplyInfoByIdsForOwner(String[] ids, Long createBy)
        {
            ownerBatchDeleteCalls++;
            int count = 0;
            for (String id : ids)
            {
                FlowApplyInfo existing = rows.get(id);
                if (existing != null && createBy.equals(existing.getCreateBy())
                        && "0".equals(existing.getDelFlag()))
                {
                    existing.setDelFlag("1");
                    count++;
                }
            }
            return count;
        }

        @Override
        public FlowApplyInfo selectByBillId(String billId)
        {
            for (FlowApplyInfo info : rows.values())
            {
                if (billId.equals(info.getBillOid()) && "0".equals(info.getDelFlag()))
                {
                    return copy(info);
                }
            }
            return null;
        }

        private static void applyChanges(FlowApplyInfo target, FlowApplyInfo source)
        {
            applyMutableChanges(target, source);
            if (source.getCreateBy() != null)
            {
                target.setCreateBy(source.getCreateBy());
            }
            if (source.getCreateTime() != null)
            {
                target.setCreateTime(source.getCreateTime());
            }
            if (source.getEpsId() != null)
            {
                target.setEpsId(source.getEpsId());
            }
            if (source.getDelFlag() != null)
            {
                target.setDelFlag(source.getDelFlag());
            }
        }

        private static void applyMutableChanges(FlowApplyInfo target, FlowApplyInfo source)
        {
            if (source.getMsgTitle() != null)
            {
                target.setMsgTitle(source.getMsgTitle());
            }
            target.setUpdateBy(source.getUpdateBy());
            target.setUpdateTime(source.getUpdateTime());
        }

        private static FlowApplyInfo copy(FlowApplyInfo source)
        {
            FlowApplyInfo copy = new FlowApplyInfo();
            copy.setId(source.getId());
            copy.setBillOid(source.getBillOid());
            copy.setCreateBy(source.getCreateBy());
            copy.setCreateTime(source.getCreateTime());
            copy.setUpdateBy(source.getUpdateBy());
            copy.setUpdateTime(source.getUpdateTime());
            copy.setEpsId(source.getEpsId());
            copy.setDelFlag(source.getDelFlag());
            copy.setMsgTitle(source.getMsgTitle());
            return copy;
        }
    }
}
