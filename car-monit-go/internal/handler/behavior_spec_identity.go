package handler

import (
	"fmt"
	"net/http"
	"os"
	"regexp"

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
// 环境标识和构建引用由部署环境注入；构建引用必须是不可变提交 SHA 或内容摘要。
// 处理器不读取业务数据，也不接收或返回任何认证凭据。
func NewBehaviorSpecIdentityHandler() (gin.HandlerFunc, error) {
	environmentID := os.Getenv("BEHAVIOR_SPEC_ENVIRONMENT_ID")
	if !behaviorSpecEnvironmentIDPattern.MatchString(environmentID) {
		return nil, fmt.Errorf("BEHAVIOR_SPEC_ENVIRONMENT_ID is missing or invalid")
	}

	buildRef := os.Getenv("BEHAVIOR_SPEC_GO_BUILD_REF")
	if !behaviorSpecBuildRefPattern.MatchString(buildRef) {
		return nil, fmt.Errorf("BEHAVIOR_SPEC_GO_BUILD_REF must be an immutable commit SHA or SHA-256 digest")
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
