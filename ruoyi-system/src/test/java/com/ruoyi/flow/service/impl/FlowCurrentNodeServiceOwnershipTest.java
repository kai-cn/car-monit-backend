package com.ruoyi.flow.service.impl;

import com.ruoyi.common.core.domain.AjaxResult;
import com.ruoyi.flow.domain.FlowApplyInfo;
import com.ruoyi.flow.domain.FlowCurrentNode;
import com.ruoyi.flow.service.IFlowApplyInfoService;
import org.junit.jupiter.api.Test;

import java.lang.reflect.Field;
import java.lang.reflect.Proxy;
import java.util.concurrent.atomic.AtomicBoolean;
import java.util.concurrent.atomic.AtomicReference;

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
}
