use std::process::Command;

fn main() {
    println!("cargo:rerun-if-changed=.git/HEAD");
    println!("cargo:rerun-if-changed=.git/index");

    let revision = Command::new("git")
        .args(["rev-parse", "HEAD"])
        .output()
        .ok()
        .filter(|output| output.status.success())
        .and_then(|output| String::from_utf8(output.stdout).ok())
        .map(|value| value.trim().to_string())
        .unwrap_or_default();

    // Cargo creates ignored target/build artifacts during CI. They do not alter the
    // source revision, so inspect tracked changes only; modified or staged source
    // files still make the build fail closed.
    let status = Command::new("git")
        .args(["status", "--porcelain", "--untracked-files=no"])
        .current_dir(env!("CARGO_MANIFEST_DIR"))
        .output()
        .ok();
    let worktree_clean = status
        .as_ref()
        .map(|output| output.status.success() && output.stdout.is_empty())
        .unwrap_or(false);
    if !worktree_clean {
        let diagnostic = status
            .as_ref()
            .map(|output| String::from_utf8_lossy(&output.stdout).trim().to_string())
            .unwrap_or_else(|| "git status could not be executed".to_string());
        println!("cargo:warning=Build identity is unknown because the tracked checkout is not clean: {diagnostic}");
    }

    let build_ref = if worktree_clean
        && revision.len() == 40
        && revision.chars().all(|character| character.is_ascii_hexdigit())
    {
        revision
    } else {
        "unknown".to_string()
    };

    // 该值在编译期写入二进制；运行时环境变量不能覆盖构建身份。
    println!("cargo:rustc-env=BEHAVIOR_SPEC_RUST_BUILD_REF={build_ref}");
}
