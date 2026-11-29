package handler

import (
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
	want := `{"build_ref":"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa","environment_id":"behavior-spec-isolated","schema_version":"1.0.0","variant":"go"}`
	if recorder.Body.String() != want+"\n" {
		t.Fatalf("body = %s, want %s", recorder.Body.String(), want)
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
