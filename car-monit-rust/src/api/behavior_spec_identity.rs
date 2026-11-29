use std::env;

use axum::http::header;
use axum::response::{IntoResponse, Response};
use axum::routing::get;
use axum::{Json, Router};
use regex::Regex;
use serde::Serialize;

use crate::state::AppState;

const IDENTITY_PATH: &str = "/.well-known/behavior-spec/identity";

#[derive(Debug, Clone, Serialize, PartialEq, Eq)]
pub(crate) struct DeploymentIdentity {
    schema_version: &'static str,
    environment_id: String,
    variant: &'static str,
    build_ref: String,
}

/// 构造并校验 Rust 服务部署身份；不读取业务数据或认证凭据。
fn build_identity(environment_id: &str, build_ref: &str) -> Result<DeploymentIdentity, String> {
    let environment_pattern = Regex::new(r"^[A-Za-z0-9][A-Za-z0-9._:-]{0,127}$")
        .expect("environment ID regex is a constant");
    let build_pattern = Regex::new(
        r"^(?:[0-9a-fA-F]{40}|[0-9a-fA-F]{64}|sha256:[0-9a-fA-F]{64}|[A-Za-z0-9._/-]+@sha256:[0-9a-fA-F]{64})$",
    )
    .expect("build reference regex is a constant");

    if !environment_pattern.is_match(environment_id) {
        return Err("BEHAVIOR_SPEC_ENVIRONMENT_ID is missing or invalid".to_string());
    }
    if !build_pattern.is_match(build_ref) {
        return Err(
            "BEHAVIOR_SPEC_RUST_BUILD_REF must be an immutable commit SHA or SHA-256 digest"
                .to_string(),
        );
    }

    Ok(DeploymentIdentity {
        schema_version: "1.0.0",
        environment_id: environment_id.to_string(),
        variant: "rust",
        build_ref: build_ref.to_string(),
    })
}

fn identity_response(identity: DeploymentIdentity) -> Response {
    let mut response: Response = Json(identity).into_response();
    response.headers_mut().insert(
        header::CACHE_CONTROL,
        axum::http::HeaderValue::from_static("no-store"),
    );
    response
}

fn identity_enabled(value: Option<&str>) -> bool {
    value
        .map(|value| value.trim().eq_ignore_ascii_case("true"))
        .unwrap_or(false)
}

/// 仅在隔离测试部署显式启用时注册匿名身份路由；默认返回空路由。
pub fn routes() -> Result<Router<AppState>, String> {
    if !identity_enabled(env::var("BEHAVIOR_SPEC_IDENTITY_ENABLED").ok().as_deref()) {
        return Ok(Router::new());
    }

    let environment_id = env::var("BEHAVIOR_SPEC_ENVIRONMENT_ID").unwrap_or_default();
    let build_ref = env!("BEHAVIOR_SPEC_RUST_BUILD_REF");
    let identity = build_identity(&environment_id, build_ref)?;

    Ok(Router::new().route(
        IDENTITY_PATH,
        get(move || {
            let identity = identity.clone();
            async move { identity_response(identity) }
        }),
    ))
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn build_revision_is_embedded_from_clean_git_worktree() {
        let build_ref = env!("BEHAVIOR_SPEC_RUST_BUILD_REF");
        assert!(build_identity("behavior-spec-isolated", build_ref).is_ok());
    }

    #[test]
    fn identity_contains_exact_contract_fields() {
        let identity = build_identity(
            "behavior-spec-isolated",
            "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
        )
        .expect("valid deployment identity");
        assert_eq!(identity.schema_version, "1.0.0");
        assert_eq!(identity.environment_id, "behavior-spec-isolated");
        assert_eq!(identity.variant, "rust");
        assert_eq!(
            identity.build_ref,
            "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"
        );
    }

    #[test]
    fn identity_response_disables_caching() {
        let identity = build_identity(
            "behavior-spec-isolated",
            "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
        )
        .expect("valid deployment identity");
        let response = identity_response(identity);
        assert_eq!(
            response.headers().get(header::CACHE_CONTROL).unwrap().to_str().unwrap(),
            "no-store"
        );
    }

    #[test]
    fn invalid_environment_and_mutable_build_refs_are_rejected() {
        assert!(build_identity("", "a".repeat(40).as_str()).is_err());
        assert!(build_identity("invalid environment", "a".repeat(40).as_str()).is_err());
        assert!(build_identity("behavior-spec-isolated", "latest").is_err());
        assert!(build_identity("behavior-spec-isolated", "").is_err());
    }

    #[test]
    fn identity_route_requires_explicit_enablement() {
        assert!(!identity_enabled(None));
        assert!(!identity_enabled(Some("false")));
        assert!(identity_enabled(Some("true")));
        assert!(identity_enabled(Some("TRUE")));
    }
}
