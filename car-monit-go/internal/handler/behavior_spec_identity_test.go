package handler

import (
	"encoding/json"
	"net/http"
	"net/http/httptest"
	"testing"

	"github.com/gin-gonic/gin"
)

func TestEmbeddedGoBuildRefComesFromCleanVcsMetadata(t *testing.T) {
	buildRef, err := embeddedGoBuildRef()
	if err != nil {
		t.Fatalf("embeddedGoBuildRef() error = %v", err)
	}
	if !behaviorSpecBuildRefPattern.MatchString(buildRef) {
		t.Fatalf("embedded Go build ref is not an immutable commit SHA: %q", buildRef)
	}
}

func TestBehaviorSpecIdentityHandlerReturnsExactContract(t *testing.T) {
	t.Setenv("BEHAVIOR_SPEC_ENVIRONMENT_ID", "behavior-spec-isolated")

	identityHandler, err := newBehaviorSpecIdentityHandler(
		"behavior-spec-isolated",
		"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
	)
	if err != nil {
		t.Fatalf("NewBehaviorSpecIdentityHandler() error = %v", err)
	}

	gin.SetMode(gin.TestMode)
	recorder := httptest.NewRecorder()
	context, _ := gin.CreateTestContext(recorder)
	context.Request = httptest.NewRequest(http.MethodGet, behaviorSpecIdentityPath, nil)
	identityHandler(context)

	if recorder.Code != http.StatusOK {
		t.Fatalf("status = %d, want %d", recorder.Code, http.StatusOK)
	}
	if recorder.Header().Get("Cache-Control") != "no-store" {
		t.Fatalf("Cache-Control = %q, want no-store", recorder.Header().Get("Cache-Control"))
	}

	var payload map[string]string
	if err := json.Unmarshal(recorder.Body.Bytes(), &payload); err != nil {
		t.Fatalf("decode identity response: %v", err)
	}
	if len(payload) != 4 {
		t.Fatalf("identity fields = %d, want exactly 4", len(payload))
	}
	if payload["schema_version"] != "1.0.0" ||
		payload["environment_id"] != "behavior-spec-isolated" ||
		payload["variant"] != "go" ||
		payload["build_ref"] != "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa" {
		t.Fatalf("unexpected identity response: %#v", payload)
	}
}

func TestBehaviorSpecIdentityHandlerRejectsInvalidEnvironmentOrBuild(t *testing.T) {
	tests := []struct {
		name          string
		environmentID string
		buildRef      string
	}{
		{name: "missing environment", environmentID: "", buildRef: "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"},
		{name: "invalid environment", environmentID: "invalid environment", buildRef: "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"},
		{name: "mutable build tag", environmentID: "behavior-spec-isolated", buildRef: "latest"},
		{name: "missing build", environmentID: "behavior-spec-isolated", buildRef: ""},
	}

	for _, test := range tests {
		t.Run(test.name, func(t *testing.T) {
			t.Setenv("BEHAVIOR_SPEC_ENVIRONMENT_ID", test.environmentID)
			if _, err := newBehaviorSpecIdentityHandler(test.environmentID, test.buildRef); err == nil {
				t.Fatal("NewBehaviorSpecIdentityHandler() error = nil, want validation error")
			}
		})
	}
}
