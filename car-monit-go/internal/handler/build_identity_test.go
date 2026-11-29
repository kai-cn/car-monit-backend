package handler

import (
	"encoding/json"
	"net/http"
	"net/http/httptest"
	"testing"

	"github.com/gin-gonic/gin"
)

func buildIdentityTestRouter() *gin.Engine {
	gin.SetMode(gin.TestMode)
	engine := gin.New()
	engine.GET("/.well-known/behavior-spec-build", BehaviorSpecBuildIdentity())
	return engine
}

func TestBehaviorSpecBuildIdentityReturnsExactRuntimeMetadata(t *testing.T) {
	t.Setenv("BEHAVIOR_SPEC_BUILD_REF", "a"+"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")
	t.Setenv("BEHAVIOR_SPEC_ENVIRONMENT_ID", "behavior-spec-isolated")

	recorder := httptest.NewRecorder()
	buildIdentityTestRouter().ServeHTTP(recorder, httptest.NewRequest(http.MethodGet, "/.well-known/behavior-spec-build", nil))

	if recorder.Code != http.StatusOK {
		t.Fatalf("status = %d, want %d; body=%s", recorder.Code, http.StatusOK, recorder.Body.String())
	}
	if recorder.Header().Get("Cache-Control") != "no-store" {
		t.Fatalf("Cache-Control = %q, want no-store", recorder.Header().Get("Cache-Control"))
	}
	var actual map[string]string
	if err := json.Unmarshal(recorder.Body.Bytes(), &actual); err != nil {
		t.Fatalf("decode response JSON: %v", err)
	}
	want := map[string]string{
		"schema_version": "1.0.0",
		"variant":        "go",
		"build_ref":      "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
		"environment_id": "behavior-spec-isolated",
	}
	if len(actual) != len(want) {
		t.Fatalf("response field count = %d, want %d; body=%s", len(actual), len(want), recorder.Body.String())
	}
	for key, value := range want {
		if actual[key] != value {
			t.Fatalf("response[%q] = %q, want %q", key, actual[key], value)
		}
	}
}

func TestBehaviorSpecBuildIdentityFailsClosedWithoutRuntimeMetadata(t *testing.T) {
	t.Setenv("BEHAVIOR_SPEC_BUILD_REF", "latest")
	t.Setenv("BEHAVIOR_SPEC_ENVIRONMENT_ID", "behavior-spec-isolated")

	recorder := httptest.NewRecorder()
	buildIdentityTestRouter().ServeHTTP(recorder, httptest.NewRequest(http.MethodGet, "/.well-known/behavior-spec-build", nil))

	if recorder.Code != http.StatusServiceUnavailable {
		t.Fatalf("status = %d, want %d", recorder.Code, http.StatusServiceUnavailable)
	}
}

func TestBehaviorSpecBuildIdentityRejectsMissingEnvironment(t *testing.T) {
	t.Setenv("BEHAVIOR_SPEC_BUILD_REF", "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb")
	t.Setenv("BEHAVIOR_SPEC_ENVIRONMENT_ID", "")

	recorder := httptest.NewRecorder()
	buildIdentityTestRouter().ServeHTTP(recorder, httptest.NewRequest(http.MethodGet, "/.well-known/behavior-spec-build", nil))

	if recorder.Code != http.StatusServiceUnavailable {
		t.Fatalf("status = %d, want %d", recorder.Code, http.StatusServiceUnavailable)
	}
}
