package com.ruoyi.flow.service.impl;

import com.ruoyi.common.core.domain.entity.SysUser;
import com.ruoyi.common.core.domain.model.LoginUser;
import com.ruoyi.flow.domain.FlowMessageDispose;
import com.ruoyi.flow.mapper.FlowMessageDisposeMapper;
import org.junit.jupiter.api.AfterEach;
import org.junit.jupiter.api.BeforeEach;
import org.junit.jupiter.api.Test;
import org.springframework.security.authentication.UsernamePasswordAuthenticationToken;
import org.springframework.security.core.context.SecurityContextHolder;

import java.lang.reflect.Field;
import java.lang.reflect.Proxy;
import java.util.Collections;
import java.util.List;
import java.util.concurrent.atomic.AtomicReference;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertNull;
import static org.junit.jupiter.api.Assertions.assertSame;

/**
 * Verifies message-disposition detail reads are restricted to the assigned user.
 */
class FlowMessageDisposeServiceOwnershipTest
{
    private static final Long CURRENT_USER_ID = 100L;

    private FlowMessageDisposeServiceImpl service;
    private AtomicReference<FlowMessageDispose> capturedQuery;
    private FlowMessageDispose ownRow;

    @BeforeEach
    void setUp() throws Exception
    {
        SysUser user = new SysUser();
        user.setUserId(CURRENT_USER_ID);
        LoginUser loginUser = new LoginUser(user, Collections.<String>emptySet());
        SecurityContextHolder.getContext().setAuthentication(
                new UsernamePasswordAuthenticationToken(loginUser, null, Collections.emptyList()));

        capturedQuery = new AtomicReference<FlowMessageDispose>();
        ownRow = new FlowMessageDispose();
        ownRow.setId("dispose-1");
        ownRow.setMid("message-1");
        ownRow.setBussId(String.valueOf(CURRENT_USER_ID));
        ownRow.setDelFlag("0");

        FlowMessageDisposeMapper mapper = (FlowMessageDisposeMapper) Proxy.newProxyInstance(
                FlowMessageDisposeMapper.class.getClassLoader(),
                new Class<?>[] { FlowMessageDisposeMapper.class },
                (proxy, method, args) -> {
                    if ("selectFlowMessageDisposeList".equals(method.getName()))
                    {
                        FlowMessageDispose query = (FlowMessageDispose) args[0];
                        capturedQuery.set(query);
                        if ("dispose-1".equals(query.getId())
                                && CURRENT_USER_ID.toString().equals(query.getBussId())
                                && "0".equals(query.getDelFlag()))
                        {
                            return Collections.singletonList(ownRow);
                        }
                        return Collections.emptyList();
                    }
                    throw new UnsupportedOperationException("Unexpected mapper method: " + method.getName());
                });

        service = new FlowMessageDisposeServiceImpl();
        Field field = FlowMessageDisposeServiceImpl.class.getDeclaredField("flowMessageDisposeMapper");
        field.setAccessible(true);
        field.set(service, mapper);
    }

    @AfterEach
    void tearDown()
    {
        SecurityContextHolder.clearContext();
    }

    @Test
    void currentRecipientCanReadItsDisposition()
    {
        FlowMessageDispose result = service.selectFlowMessageDisposeByIdForCurrentUser("dispose-1");

        assertSame(ownRow, result);
        assertEquals("dispose-1", capturedQuery.get().getId());
        assertEquals(CURRENT_USER_ID.toString(), capturedQuery.get().getBussId());
        assertEquals("0", capturedQuery.get().getDelFlag());
    }

    @Test
    void foreignOrMissingDispositionIsNotReadable()
    {
        FlowMessageDispose result = service.selectFlowMessageDisposeByIdForCurrentUser("foreign-id");

        assertNull(result);
        assertEquals(CURRENT_USER_ID.toString(), capturedQuery.get().getBussId());
    }
}
