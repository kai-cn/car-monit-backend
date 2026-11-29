// 只读部署身份端点，供隔离行为矩阵核验实际运行版本。

use axum::http::{header, HeaderMap, HeaderValue, StatusCode};
use axum::response::{IntoResponse, Response};
use axum::Json;
use serde_json::{json, Value};

fn valid_build_ref(value: &str) -> bool {
    let digest = value.strip_prefix("sha256:").unwrap_or(value);
    (digest.len() == 40 || digest.len() == 64)
        && digest.bytes().all(|byte| byte.is_ascii_hexdigit() && !byte.is_ascii_uppercase())
        && (!value.starts_with("sha256:") || digest.len() == 64)
}

fn valid_environment_id(value: &str) -> bool {
    let mut chars = value.chars();
    matches!(chars.next(), Some(ch) if ch.is_ascii_alphanumeric())
        && value.len() <= 128
        && value
            .bytes()
            .all(|byte| byte.is_ascii_alphanumeric() || b"._:-".contains(&byte))
}

pub fn identity_payload(build_ref: &str, environment_id: &str) -> Option<Value> {
    if !valid_build_ref(build_ref) || !valid_environment_id(environment_id) {
        return None;
    }
    Some(json!({
        "schema_version": "1.0.0",
        "variant": "rust",
        "build_ref": build_ref,
        "environment_id": environment_id
    }))
}

pub async fn handler() -> Response {
    let build_ref = std::env::var("BEHAVIOR_SPEC_BUILD_REF").unwrap_or_default();
    let environment_id = std::env::var("BEHAVIOR_SPEC_ENVIRONMENT_ID").unwrap_or_default();
    let mut headers = HeaderMap::new();
    headers.insert(header::CACHE_CONTROL, HeaderValue::from_static("no-store"));

    match identity_payload(&build_ref, &environment_id) {
        Some(payload) => (StatusCode::OK, headers, Json(payload)).into_response(),
        None => (
            StatusCode::SERVICE_UNAVAILABLE,
            headers,
            Json(json!({"error": "build identity is not configured"})),
        )
            .into_response(),
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn accepts_only_immutable_build_references() {
        assert!(identity_payload(&"a".repeat(40), "isolated-staging-01").is_some());
        assert!(identity_payload(&format!("sha256:{}", "b".repeat(64)), "isolated-staging-01").is_some());
        assert!(identity_payload("release-2026.11.29", "isolated-staging-01").is_none());
        assert!(identity_payload("latest", "isolated-staging-01").is_none());
    }

    #[test]
    fn rejects_missing_or_invalid_environment_identity() {
        assert!(identity_payload(&"a".repeat(40), "").is_none());
        assert!(identity_payload(&"a".repeat(40), "bad environment").is_none());
    }

    #[test]
    fn response_is_exactly_the_four_contract_fields() {
        let payload = identity_payload(&"c".repeat(40), "isolated-staging-01").unwrap();
        let object = payload.as_object().unwrap();
        assert_eq!(object.len(), 4);
        assert_eq!(object["variant"], "rust");
    }
}
