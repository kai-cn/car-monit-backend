package handler

import (
	"fmt"
	"net/http"
	"os"
	"regexp"
	"runtime/debug"

	"github.com/gin-gonic/gin"
)

const behaviorSpecIdentityPath = "/.well-known/behavior-spec/identity"

var (
	behaviorSpecEnvironmentIDPattern = regexp.MustCompile(`^[A-Za-z0-9][A-Za-z0-9._:-]{0,127}$`)
	behaviorSpecBuildRefPattern      = regexp.MustCompile(`^(?:[0-9a-fA-F]{40}|[0-9a-fA-F]{64}|sha256:[0-9a-fA-F]{64}|[A-Za-z0-9._/-]+@sha256:[0-9a-fA-F]{64})$`)
)

type behaviorSpecIdentity struct {
	SchemaVersion string `json:"schema_version"`
	EnvironmentID string `json:"environment_id"`
	Variant       string `json:"variant"`
	BuildRef      string `json:"build_ref"`
}

// NewBehaviorSpecIdentityHandler 构造隔离行为测试部署身份处理器。
//
// 环境标识由部署环境注入；构建引用必须来自 Go 二进制内嵌的 VCS 元数据，不能由运行时变量覆盖。
// 处理器不读取业务数据，也不接收或返回任何认证凭据。
func NewBehaviorSpecIdentityHandler() (gin.HandlerFunc, error) {
	environmentID := os.Getenv("BEHAVIOR_SPEC_ENVIRONMENT_ID")
	buildRef, err := embeddedGoBuildRef()
	if err != nil {
		return nil, err
	}
	return newBehaviorSpecIdentityHandler(environmentID, buildRef)
}

func embeddedGoBuildRef() (string, error) {
	info, ok := debug.ReadBuildInfo()
	if !ok {
		return "", fmt.Errorf("Go binary does not contain VCS build metadata")
	}
	var revision string
	var modified string
	for _, setting := range info.Settings {
		switch setting.Key {
		case "vcs.revision":
			revision = setting.Value
		case "vcs.modified":
			modified = setting.Value
		}
	}
	if modified != "false" {
		return "", fmt.Errorf("Go binary must be built from a clean Git worktree")
	}
	if !behaviorSpecBuildRefPattern.MatchString(revision) {
		return "", fmt.Errorf("Go binary VCS revision is missing or is not an immutable commit SHA")
	}
	return revision, nil
}

func newBehaviorSpecIdentityHandler(environmentID, buildRef string) (gin.HandlerFunc, error) {
	if !behaviorSpecEnvironmentIDPattern.MatchString(environmentID) {
		return nil, fmt.Errorf("BEHAVIOR_SPEC_ENVIRONMENT_ID is missing or invalid")
	}
	if !behaviorSpecBuildRefPattern.MatchString(buildRef) {
		return nil, fmt.Errorf("embedded Go build ref must be an immutable commit SHA or SHA-256 digest")
	}

	identity := behaviorSpecIdentity{
		SchemaVersion: "1.0.0",
		EnvironmentID: environmentID,
		Variant:       "go",
		BuildRef:      buildRef,
	}

	return func(c *gin.Context) {
		c.Header("Cache-Control", "no-store")
		c.JSON(http.StatusOK, identity)
	}, nil
}
