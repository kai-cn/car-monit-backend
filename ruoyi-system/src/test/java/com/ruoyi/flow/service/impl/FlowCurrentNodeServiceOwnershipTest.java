package com.ruoyi.flow.service.impl;

import com.ruoyi.common.core.domain.AjaxResult;
import com.ruoyi.flow.domain.FlowApplyInfo;
import com.ruoyi.flow.domain.FlowCurrentNode;
import com.ruoyi.flow.domain.FlowName;
import com.ruoyi.flow.domain.FlowTemplate;
import com.ruoyi.flow.domain.FlowMessageInfo;
import com.ruoyi.flow.mapper.FlowCurrentNodeMapper;
import com.ruoyi.flow.mapper.FlowNameMapper;
import com.ruoyi.flow.mapper.FlowTemplateMapper;
import com.ruoyi.flow.service.IFlowMessageInfoService;
import com.ruoyi.flow.service.IFlowApplyInfoService;
import org.junit.jupiter.api.Test;

import java.lang.reflect.Field;
import java.lang.reflect.InvocationHandler;
import java.lang.reflect.Proxy;
import java.util.concurrent.atomic.AtomicBoolean;
import java.util.concurrent.atomic.AtomicReference;
import java.util.Collections;
import java.util.List;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertTrue;

/**
 * Ensures a non-creator cannot withdraw another user's workflow before side effects begin.
 */
class FlowCurrentNodeServiceOwnershipTest
{
    @Test
    void foreignCreatorIsRejectedBeforeAnyWorkflowMutation() throws Exception
    {
        AtomicReference<String> lookedUpBillOid = new AtomicReference<String>();
        AtomicBoolean ownershipChecked = new AtomicBoolean(false);

        IFlowApplyInfoService applyInfoService = (IFlowApplyInfoService) Proxy.newProxyInstance(
                IFlowApplyInfoService.class.getClassLoader(),
                new Class<?>[] { IFlowApplyInfoService.class },
                (proxy, method, args) -> {
                    if ("selectByBillId".equals(method.getName()))
                    {
                        lookedUpBillOid.set((String) args[0]);
                        FlowApplyInfo applyInfo = new FlowApplyInfo();
                        applyInfo.setId("persisted-application-id");
                        applyInfo.setBillOid((String) args[0]);
                        applyInfo.setCreateBy(200L);
                        applyInfo.setDelFlag("0");
                        return applyInfo;
                    }
                    if ("isCreatedByCurrentUser".equals(method.getName()))
                    {
                        ownershipChecked.set(true);
                        return false;
                    }
                    throw new UnsupportedOperationException("Unexpected method: " + method.getName());
                });

        FlowCurrentNodeServiceImpl service = new FlowCurrentNodeServiceImpl();
        Field field = FlowCurrentNodeServiceImpl.class.getDeclaredField("flowApplyInfoService");
        field.setAccessible(true);
        field.set(service, applyInfoService);

        FlowCurrentNode request = new FlowCurrentNode();
        request.setBillOid("bill-owned-by-someone-else");
        // A caller-controlled id must not be trusted as the application ID.
        request.setId("attacker-supplied-id");

        AjaxResult result = service.submitReturn(request);

        assertTrue(result.isError());
        assertEquals("bill-owned-by-someone-else", lookedUpBillOid.get());
        assertTrue(ownershipChecked.get());
        assertEquals("撤销失败，申请不存在或无权撤销", result.get(AjaxResult.MSG_TAG));
    }

    @Test
    void creatorWithdrawsOnlyTheApplicationResolvedFromBillId() throws Exception
    {
        AtomicReference<String> deletedApplicationId = new AtomicReference<String>();
        FlowApplyInfo persisted = new FlowApplyInfo();
        persisted.setId("persisted-application-id");
        persisted.setBillOid("owned-bill");
        persisted.setCreateBy(100L);
        persisted.setDelFlag("0");

        IFlowApplyInfoService applyInfoService = (IFlowApplyInfoService) Proxy.newProxyInstance(
                IFlowApplyInfoService.class.getClassLoader(),
                new Class<?>[] { IFlowApplyInfoService.class },
                (proxy, method, args) -> {
                    if ("selectByBillId".equals(method.getName()))
                    {
                        return persisted;
                    }
                    if ("isCreatedByCurrentUser".equals(method.getName()))
                    {
                        return true;
                    }
                    if ("deleteFlowApplyInfoById".equals(method.getName()))
                    {
                        deletedApplicationId.set((String) args[0]);
                        return AjaxResult.success(1);
                    }
                    throw new UnsupportedOperationException("Unexpected apply-info method: " + method.getName());
                });

        FlowCurrentNode node = new FlowCurrentNode();
        node.setId("untrusted-request-id");
        node.setCurrentOid("current-node");
        FlowCurrentNodeMapper currentNodeMapper = (FlowCurrentNodeMapper) Proxy.newProxyInstance(
                FlowCurrentNodeMapper.class.getClassLoader(),
                new Class<?>[] { FlowCurrentNodeMapper.class },
                (proxy, method, args) -> {
                    if ("selectFlowCurrentNodeList".equals(method.getName()))
                    {
                        return Collections.singletonList(node);
                    }
                    if ("deleteByBillId".equals(method.getName()) || "updateFlowTable".equals(method.getName()))
                    {
                        return 1;
                    }
                    return defaultValue(method.getReturnType());
                });

        FlowTemplate template = new FlowTemplate();
        template.setPreviousNodeOid("0");
        template.setFlowOid("flow-1");
        FlowTemplateMapper templateMapper = (FlowTemplateMapper) Proxy.newProxyInstance(
                FlowTemplateMapper.class.getClassLoader(),
                new Class<?>[] { FlowTemplateMapper.class },
                (proxy, method, args) -> "selectFlowTemplateById".equals(method.getName()) ? template : null);

        FlowName flowName = new FlowName();
        flowName.setBussName("business_table");
        FlowNameMapper nameMapper = (FlowNameMapper) Proxy.newProxyInstance(
                FlowNameMapper.class.getClassLoader(),
                new Class<?>[] { FlowNameMapper.class },
                (proxy, method, args) -> "selectFlowNameById".equals(method.getName()) ? flowName : null);

        IFlowMessageInfoService messageInfoService = (IFlowMessageInfoService) Proxy.newProxyInstance(
                IFlowMessageInfoService.class.getClassLoader(),
                new Class<?>[] { IFlowMessageInfoService.class },
                (proxy, method, args) -> {
                    if ("selectFlowMessageInfoList".equals(method.getName()))
                    {
                        return Collections.<FlowMessageInfo>emptyList();
                    }
                    throw new UnsupportedOperationException("Unexpected message-info method: " + method.getName());
                });

        FlowCurrentNodeServiceImpl service = new FlowCurrentNodeServiceImpl();
        setField(service, "flowApplyInfoService", applyInfoService);
        setField(service, "flowCurrentNodeMapper", currentNodeMapper);
        setField(service, "flowTemplateMapper", templateMapper);
        setField(service, "flowNameMapper", nameMapper);
        setField(service, "flowMessageInfoService", messageInfoService);

        FlowCurrentNode request = new FlowCurrentNode();
        request.setBillOid("owned-bill");
        request.setId("untrusted-request-id");

        AjaxResult result = service.submitReturn(request);

        assertTrue(result.isSuccess());
        assertEquals("persisted-application-id", deletedApplicationId.get());
    }

    private static void setField(Object target, String fieldName, Object value) throws Exception
    {
        Field field = FlowCurrentNodeServiceImpl.class.getDeclaredField(fieldName);
        field.setAccessible(true);
        field.set(target, value);
    }

    private static Object defaultValue(Class<?> type)
    {
        if (type == Integer.TYPE)
        {
            return 0;
        }
        if (type == Long.TYPE)
        {
            return 0L;
        }
        if (type == Boolean.TYPE)
        {
            return false;
        }
        return null;
    }
}
