package com.ruoyi.dws.worker.support;

import org.junit.jupiter.api.Test;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertThrows;

class SchemaGuardTest {

    @Test
    void acceptsNormalSchemaNames() {
        assertEquals("jl_data01", SchemaGuard.require("jl_data01"));
        assertEquals("jl_e2e", SchemaGuard.require("jl_e2e"));
        assertEquals("_x1", SchemaGuard.require("_x1"));
    }

    @Test
    void rejectsInjectionAttempts() {
        assertThrows(IllegalArgumentException.class,
                () -> SchemaGuard.require("jl_data01; DROP TABLE dws_escape_daily"));
        assertThrows(IllegalArgumentException.class,
                () -> SchemaGuard.require("jl_data01.dws_escape_daily"));
        assertThrows(IllegalArgumentException.class,
                () -> SchemaGuard.require("1abc"));
        assertThrows(IllegalArgumentException.class,
                () -> SchemaGuard.require(""));
        assertThrows(IllegalArgumentException.class,
                () -> SchemaGuard.require(null));
    }

    @Test
    void rejectsOverlongIdentifier() {
        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < 64; i++) {
            sb.append('a');
        }
        assertThrows(IllegalArgumentException.class, () -> SchemaGuard.require(sb.toString()));
    }
}
