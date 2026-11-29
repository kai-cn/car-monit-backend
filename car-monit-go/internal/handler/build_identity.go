package handler

import (
	"net/http"
	"os"
	"regexp"

	"github.com/gin-gonic/gin"
)

var (
	behaviorBuildRefPattern    = regexp.MustCompile(`^(?:[0-9a-f]{40}|[0-9a-f]{64}|sha256:[0-9a-f]{64})$`)
	behaviorEnvironmentPattern = regexp.MustCompile(`^[A-Za-z0-9][A-Za-z0-9._:-]{0,127}$`)
)

// BehaviorSpecBuildIdentity exposes a minimal read-only deployment identity.
func BehaviorSpecBuildIdentity() gin.HandlerFunc {
	return func(c *gin.Context) {
		c.Header("Cache-Control", "no-store")
		buildRef := os.Getenv("BEHAVIOR_SPEC_BUILD_REF")
		environmentID := os.Getenv("BEHAVIOR_SPEC_ENVIRONMENT_ID")
		if !behaviorBuildRefPattern.MatchString(buildRef) ||
			!behaviorEnvironmentPattern.MatchString(environmentID) {
			c.JSON(http.StatusServiceUnavailable, gin.H{"error": "build identity is not configured"})
			return
		}
		c.JSON(http.StatusOK, gin.H{
			"schema_version": "1.0.0",
			"variant":        "go",
			"build_ref":      buildRef,
			"environment_id": environmentID,
		})
	}
}
