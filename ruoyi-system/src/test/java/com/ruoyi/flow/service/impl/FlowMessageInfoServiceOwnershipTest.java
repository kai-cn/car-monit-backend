package com.ruoyi.flow.service.impl;

import com.ruoyi.common.core.domain.entity.SysUser;
import com.ruoyi.common.core.domain.model.LoginUser;
import com.ruoyi.flow.domain.FlowMessageDispose;
import com.ruoyi.flow.domain.FlowMessageInfo;
import com.ruoyi.flow.mapper.FlowMessageDisposeMapper;
import com.ruoyi.flow.mapper.FlowMessageInfoMapper;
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
 * Verifies that message detail access requires an active recipient assignment.
 */
class FlowMessageInfoServiceOwnershipTest
{
    private static final Long CURRENT_USER_ID = 100L;

    private FlowMessageInfoServiceImpl service;
    private FlowMessageInfo persistedMessage;
    private AtomicReference<FlowMessageDispose> recipientQuery;

    @BeforeEach
    void setUp() throws Exception
    {
        SysUser user = new SysUser();
        user.setUserId(CURRENT_USER_ID);
        LoginUser loginUser = new LoginUser(user, Collections.<String>emptySet());
        SecurityContextHolder.getContext().setAuthentication(
                new UsernamePasswordAuthenticationToken(loginUser, null, Collections.emptyList()));

        persistedMessage = new FlowMessageInfo();
        persistedMessage.setId("message-1");
        persistedMessage.setDelFlag("0");
        persistedMessage.setBillOid("bill-1");
        recipientQuery = new AtomicReference<FlowMessageDispose>();

        FlowMessageInfoMapper messageMapper = (FlowMessageInfoMapper) Proxy.newProxyInstance(
                FlowMessageInfoMapper.class.getClassLoader(),
                new Class<?>[] { FlowMessageInfoMapper.class },
                (proxy, method, args) -> {
                    if ("selectFlowMessageInfoById".equals(method.getName()))
                    {
                        return persistedMessage;
                    }
                    throw new UnsupportedOperationException("Unexpected message mapper method: " + method.getName());
                });

        FlowMessageDisposeMapper disposeMapper = (FlowMessageDisposeMapper) Proxy.newProxyInstance(
                FlowMessageDisposeMapper.class.getClassLoader(),
                new Class<?>[] { FlowMessageDisposeMapper.class },
                (proxy, method, args) -> {
                    if ("selectFlowMessageDisposeList".equals(method.getName()))
                    {
                        FlowMessageDispose query = (FlowMessageDispose) args[0];
                        recipientQuery.set(query);
                        if ("message-1".equals(query.getMid()) && CURRENT_USER_ID.toString().equals(query.getBussId()))
                        {
                            FlowMessageDispose row = new FlowMessageDispose();
                            row.setMid(query.getMid());
                            row.setBussId(query.getBussId());
                            return Collections.singletonList(row);
                        }
                        return Collections.emptyList();
                    }
                    throw new UnsupportedOperationException("Unexpected dispose mapper method: " + method.getName());
                });

        service = new FlowMessageInfoServiceImpl();
        setField(service, "flowMessageInfoMapper", messageMapper);
        setField(service, "flowMessageDisposeMapper", disposeMapper);
    }

    @AfterEach
    void tearDown()
    {
        SecurityContextHolder.clearContext();
    }

    @Test
    void activeRecipientCanReadAssignedMessage()
    {
        FlowMessageInfo result = service.selectFlowMessageInfoByIdForCurrentUser("message-1");

        assertSame(persistedMessage, result);
        assertEquals("message-1", recipientQuery.get().getMid());
        assertEquals(CURRENT_USER_ID.toString(), recipientQuery.get().getBussId());
    }

    @Test
    void messageWithoutCurrentUsersRecipientRowIsNotReadable()
    {
        recipientQuery.set(null);
        FlowMessageInfo result = service.selectFlowMessageInfoByIdForCurrentUser("another-message");

        assertNull(result);
    }

    @Test
    void deletedMessageIsNotReadableEvenWhenRecipientRowExists()
    {
        persistedMessage.setDelFlag("1");

        FlowMessageInfo result = service.selectFlowMessageInfoByIdForCurrentUser("message-1");

        assertNull(result);
        assertNull(recipientQuery.get());
    }

    private static void setField(Object target, String name, Object value) throws Exception
    {
        Field field = FlowMessageInfoServiceImpl.class.getDeclaredField(name);
        field.setAccessible(true);
        field.set(target, value);
    }
}
