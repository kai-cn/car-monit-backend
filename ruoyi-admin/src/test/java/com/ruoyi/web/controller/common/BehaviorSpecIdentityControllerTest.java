package com.ruoyi.web.controller.common;

import java.util.Arrays;
import java.util.Map;

import org.junit.jupiter.api.Test;
import org.springframework.boot.autoconfigure.condition.ConditionalOnProperty;
import org.springframework.http.HttpStatus;
import org.springframework.http.MediaType;
import org.springframework.http.ResponseEntity;
import org.springframework.web.bind.annotation.GetMapping;

import com.ruoyi.common.annotation.Anonymous;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertFalse;
import static org.junit.jupiter.api.Assertions.assertNotNull;
import static org.junit.jupiter.api.Assertions.assertThrows;
import static org.junit.jupiter.api.Assertions.assertTrue;

/**
 * 隔离行为测试部署身份端点的配置与响应契约测试。
 */
class BehaviorSpecIdentityControllerTest
{
    @Test
    void returnsOnlyTheFourContractFields()
    {
        BehaviorSpecIdentityController controller =
                new BehaviorSpecIdentityController("behavior-spec-isolated", "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa");

        ResponseEntity<Map<String, String>> response = controller.getIdentity();
        Map<String, String> identity = response.getBody();

        assertEquals(HttpStatus.OK, response.getStatusCode());
        assertEquals(MediaType.APPLICATION_JSON, response.getHeaders().getContentType());
        assertTrue(response.getHeaders().getCacheControl().contains("no-store"));
        assertNotNull(identity);
        assertEquals(4, identity.size());
        assertEquals("1.0.0", identity.get("schema_version"));
        assertEquals("behavior-spec-isolated", identity.get("environment_id"));
        assertEquals("java", identity.get("variant"));
        assertEquals("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", identity.get("build_ref"));
    }

    @Test
    void rejectsMissingOrInvalidEnvironmentIdentity()
    {
        assertThrows(IllegalStateException.class,
                () -> new BehaviorSpecIdentityController("", "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"));
        assertThrows(IllegalStateException.class,
                () -> new BehaviorSpecIdentityController("invalid environment", "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"));
    }

    @Test
    void buildReferenceComesFromBuildGeneratedGitProperties()
    {
        String buildRef = BehaviorSpecIdentityController.loadEmbeddedBuildRef();
        assertEquals(40, buildRef.length());
        assertTrue(buildRef.matches("[0-9a-fA-F]{40}"));
    }

    @Test
    void rejectsMutableOrMissingBuildReferences()
    {
        assertThrows(IllegalStateException.class,
                () -> new BehaviorSpecIdentityController("behavior-spec-isolated", "latest"));
        assertThrows(IllegalStateException.class,
                () -> new BehaviorSpecIdentityController("behavior-spec-isolated", ""));
    }

    @Test
    void endpointIsAnonymousButDisabledUnlessExplicitlyEnabled()
    {
        assertNotNull(BehaviorSpecIdentityController.class.getAnnotation(Anonymous.class));

        ConditionalOnProperty condition =
                BehaviorSpecIdentityController.class.getAnnotation(ConditionalOnProperty.class);
        assertNotNull(condition);
        assertEquals("behavior-spec.identity.enabled", condition.name()[0]);
        assertEquals("true", condition.havingValue());
        assertFalse(condition.matchIfMissing());

        GetMapping mapping = Arrays.stream(BehaviorSpecIdentityController.class.getDeclaredMethods())
                .filter(method -> method.getName().equals("getIdentity"))
                .findFirst()
                .orElseThrow(AssertionError::new)
                .getAnnotation(GetMapping.class);
        assertNotNull(mapping);
        assertTrue(Arrays.asList(mapping.value()).contains("/.well-known/behavior-spec/identity"));
    }
}
