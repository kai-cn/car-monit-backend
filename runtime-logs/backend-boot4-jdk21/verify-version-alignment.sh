#!/usr/bin/env bash
# @description 校验 backend 与 car-monit-api 的 JDK / Spring Boot / 共用依赖版本是否一致，
#              并断言 backend 已清除 ES/Kafka/ShardingSphere/MySQL 等数据面客户端：
#              1) 根 POM 版本属性对照（boot、druid、mybatis-plus、pagehelper、fastjson2、hutool、forest、lombok）；
#              2) 若两侧已构建 jar 存在，逐项对比 BOOT-INF/lib 内共用依赖版本与 backend class major；
#              3) POM/源码/jar 均不得残留 ES/Kafka/CDC/ShardingSphere/MySQL 依赖。
# @author Tencent Hunyuan Hy
# @date 2026-12-29 11:35:00
# @usage bash runtime-logs/backend-boot4-jdk21/verify-version-alignment.sh
# @dependencies python3、已构建的 backend/api jar（jar 缺失时仅校验 POM 属性）
# @sideEffect 只读校验，不修改任何文件
set -euo pipefail

ROOT_B="${ROOT_B:-/mnt/d/work/IdeaProjects/car-monit-backend-new}"
ROOT_A="${ROOT_A:-/mnt/d/work/IdeaProjects/car-monit-api}"

python3 - "$ROOT_B" "$ROOT_A" <<'PY'
import re
import struct
import sys
import zipfile
import xml.etree.ElementTree as ET
from pathlib import Path

root_b = Path(sys.argv[1])
root_a = Path(sys.argv[2])


def props(pom_path: Path):
    tree = ET.parse(pom_path)
    root = tree.getroot()
    ns = {"m": "http://maven.apache.org/POM/4.0.0"}
    out = {}
    for p in root.findall("./m:properties/*", ns):
        tag = p.tag.split("}")[-1]
        out[tag] = (p.text or "").strip()
    parent = root.find("./m:parent/m:version", ns)
    if parent is not None and parent.text:
        out["_parent_version"] = parent.text.strip()
    return out


pb = props(root_b / "pom.xml")
pa = props(root_a / "pom.xml")

# 后端属性名 -> api 属性名（值必须一致）
pairs = {
    "java.version": "java.version",
    "spring-boot.version": "_parent_version",
    "druid.version": "druid.version",
    "mybatis-plus.version": "mybatis-plus.version",
    "dynamic-datasource.version": "dynamic-datasource.version",
    "pagehelper.boot.version": "pagehelper.boot.version",
    "fastjson.version": "fastjson2.version",
    "hutool.version": "hutool.version",
    "forest.version": "forest.version",
    "lombok.version": "lombok.version",
}

# api 根 POM 将 jackson-databind 版本直接写在 dependencyManagement 中（不是 property），单独解析对照。
def managed_dep_version(pom_path: Path, group_id: str, artifact_id: str):
    root = ET.parse(pom_path).getroot()
    ns = {"m": "http://maven.apache.org/POM/4.0.0"}
    for dep in root.findall("./m:dependencyManagement/m:dependencies/m:dependency", ns):
        g = dep.findtext("./m:groupId", default="", namespaces=ns)
        a = dep.findtext("./m:artifactId", default="", namespaces=ns)
        if g == group_id and a == artifact_id:
            return dep.findtext("./m:version", default="", namespaces=ns)
    return None

api_jackson2 = managed_dep_version(root_a / "pom.xml", "com.fasterxml.jackson.core", "jackson-databind")
if api_jackson2 is not None:
    pairs["jackson-databind.version"] = "_jackson-databind"
    pa["_jackson-databind"] = api_jackson2

errors = []
print("=== POM 属性对照 ===")
for bk, ak in pairs.items():
    bv = pb.get(bk)
    av = pa.get(ak)
    ok = bv is not None and av is not None and bv == av
    print(f"{bk:28} backend={bv!s:12} api({ak})={av!s:12} {'OK' if ok else 'MISMATCH'}")
    if not ok:
        errors.append(f"POM 属性不一致: backend.{bk}={bv} vs api.{ak}={av}")

if pb.get("java.version") != "21":
    errors.append("backend java.version 必须为 21")
if pb.get("spring-boot.version") != "4.1.2":
    errors.append("backend spring-boot.version 必须为 4.1.2")

jar_b = root_b / "ruoyi-admin/target/ruoyi-admin.jar"
jar_a = root_a / "pro-business-api/target/pro-business-api-1.0.jar"
if jar_b.exists():
    z = zipfile.ZipFile(jar_b)
    cls = z.read("BOOT-INF/classes/com/ruoyi/RuoYiApplication.class")
    major = struct.unpack(">H", cls[6:8])[0]
    print(f"\nbackend jar class_major={major}")
    if major != 65:
        errors.append(f"backend jar class_major={major}，期望 65（Java 21）")
    libs_b = [n.split("/")[-1] for n in z.namelist() if n.endswith(".jar")]
    forbidden_jar_prefixes = [
        "elasticsearch-", "kafka-clients-", "spring-kafka-", "zstd-jni-", "snappy-java-",
        "lz4-java-", "shardingsphere-", "mysql-connector-", "p6spy-", "avatica-core-", "jts-core-",
    ]
    leaked = [n for n in libs_b if any(n.startswith(p) for p in forbidden_jar_prefixes)]
    if leaked:
        errors.append(f"backend jar 残留已清理的数据面依赖: {leaked[:12]}")
    if jar_a.exists():
        z_a = zipfile.ZipFile(jar_a)
        libs_a = [n.split("/")[-1] for n in z_a.namelist() if n.endswith(".jar")]
        shared_prefixes = [
            "spring-boot-", "spring-core-", "spring-security-core-", "druid-",
            "mybatis-plus-", "dynamic-datasource-", "pagehelper-", "fastjson2-", "jackson-databind-",
            "jackson-core-", "postgresql-", "lettuce-core-", "hutool-all-",
        ]
        print("=== jar 共用依赖版本对照 ===")
        for prefix in shared_prefixes:
            # 仅比较精确的版本化 jar 名，避免把 starter/扩展模块误当版本项
            def pick(names, p):
                return sorted({n[len(p):-4] for n in names if n.startswith(p) and n.endswith(".jar") and n[len(p):-4].split(".")[0].isdigit()})
            bv = pick(libs_b, prefix)
            av = pick(libs_a, prefix)
            if not bv or not av:
                continue
            ok = bv == av
            print(f"{prefix:24} backend={','.join(bv):18} api={','.join(av):18} {'OK' if ok else 'MISMATCH'}")
            if not ok:
                errors.append(f"jar 版本不一致: {prefix} backend={bv} api={av}")
    else:
        print(f"warning: 未找到 api jar（{jar_a}），跳过 jar 逐项对比")
else:
    print(f"warning: 未找到 backend jar（{jar_b}），跳过 jar 校验；可先执行 build-backend-jdk21.sh")

# 源码与 POM 回归门禁：backend 不再直连 ES/Kafka/CDC/ShardingSphere
import_paths = []
for base in ("ruoyi-admin", "ruoyi-framework", "ruoyi-system", "ruoyi-quartz", "ruoyi-generator", "ruoyi-common"):
    for p in (root_b / base / "src/main/java").rglob("*.java"):
        if any(part in ("target",) for part in p.parts):
            continue
        t = p.read_text(encoding="utf-8", errors="ignore")
        if any(k in t for k in (
            "org.springframework.kafka", "org.apache.kafka", "co.elastic.clients",
            "org.elasticsearch", "org.apache.shardingsphere", "com.ruoyi.base.kafka",
            "com.ruoyi.base.elasticsearch", "com.ruoyi.base.service.cdc",
        )):
            import_paths.append(str(p.relative_to(root_b)))
if import_paths:
    errors.append(f"源码仍引用已清理的数据面客户端: {import_paths[:10]}")
for pom in ("pom.xml", "ruoyi-admin/pom.xml", "ruoyi-framework/pom.xml", "ruoyi-system/pom.xml"):
    t = (root_b / pom).read_text(encoding="utf-8", errors="ignore")
    for bad in ("elasticsearch-java", "kafka-clients", "spring-kafka", "shardingsphere-jdbc", "shardingsphere-sharding-core", "mysql-connector-j", "p6spy"):
        if bad in t:
            errors.append(f"{pom} 仍声明已清理依赖片段: {bad}")
            break

if errors:
    print("\n=== FAILED ===")
    for e in errors:
        print("-", e)
    sys.exit(1)
print("\n=== PASS: backend 与 api 版本对齐 + 数据面依赖清理校验通过 ===")
PY
