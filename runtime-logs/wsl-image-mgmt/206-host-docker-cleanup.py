#!/usr/bin/env python3
# -*- coding: utf-8 -*-
# @description 清理宿主 Docker 冗余镜像：仅保留 WSL Compose（/srv/compose/wsl-services 与 /srv/compose/wsl-ha）引用的镜像、
#              运行中容器镜像（kindest/node、registry:2 等）以及镜像重建基础镜像（python:3.12-slim）；
#              CNCF 栈/旧版本/历史构建/已推送到本地 registry 的 kind 专用镜像全部删除（按 image ID 全 tag 删除）。
# @author Tencent Hunyuan Hy
# @date 2027-01-01 21:30:00
# @usage python3 runtime-logs/wsl-image-mgmt/206-host-docker-cleanup.py [--dry-run]
# @dependencies WSL Docker；已执行 172/201/202
import json
import subprocess
import sys
from pathlib import Path

DRY = '--dry-run' in sys.argv
COMPOSE_FILES = ['/srv/compose/wsl-services/docker-compose.yml'] + sorted(str(p) for p in Path('/srv/compose/wsl-ha').glob('*.yml'))
EXTRA_KEEP_REFS = ['python:3.12-slim', 'kindest/node:v1.32.2']


def run(cmd, check=False):
    p = subprocess.run(cmd, capture_output=True, text=True)
    if check and p.returncode != 0:
        raise RuntimeError(f"cmd failed: {' '.join(cmd)}\n{p.stderr[:400]}")
    return p


def compose_images():
    refs = set()
    for f in COMPOSE_FILES:
        try:
            for line in Path(f).read_text(encoding='utf-8').splitlines():
                s = line.strip()
                if s.startswith('image:'):
                    refs.add(s.split(':', 1)[1].strip().strip('"').strip("'"))
        except FileNotFoundError:
            pass
    return refs


def inspect_id(ref):
    p = run(['docker', 'image', 'inspect', '--format', '{{.Id}}', ref])
    return p.stdout.strip() if p.returncode == 0 and p.stdout.strip() else None


def main():
    keep_ids = {}
    missing_refs = []
    refs = sorted(set(compose_images()) | set(EXTRA_KEEP_REFS))
    for ref in refs:
        iid = inspect_id(ref)
        if iid:
            keep_ids[iid] = ref
        else:
            # 记下缺失（例如 legacy profile 镜像可能已不存在），不算错误
            missing_refs.append(ref)
    # 运行中容器镜像（含 kind 节点/registry）
    p = run(['docker', 'ps', '-q'])
    for cid in p.stdout.split():
        q = run(['docker', 'inspect', '--format', '{{.Image}}', cid])
        iid = q.stdout.strip()
        if iid:
            keep_ids.setdefault(iid, f'container:{cid[:12]}')
    print(f"keep_ids={len(keep_ids)} compose_refs={len(refs)} missing_compose_refs={len(missing_refs)}")
    if missing_refs:
        print('missing_compose_refs:', missing_refs)

    # 列出所有镜像（按 ID 聚合 tags）
    q = run(['docker', 'images', '--no-trunc', '--format', '{{.ID}}\t{{.Repository}}:{{.Tag}}\t{{.Size}}'])
    by_id = {}
    for line in q.stdout.splitlines():
        parts = line.split('\t')
        if len(parts) != 3:
            continue
        iid, ref, size = parts
        by_id.setdefault(iid, {'refs': [], 'size': size})
        by_id[iid]['refs'].append(ref)
    print(f"host_images_total={len(by_id)} keep={len(keep_ids)} to_remove={sum(1 for i in by_id if i not in keep_ids)}")
    for iid, info in sorted(by_id.items()):
        if iid in keep_ids:
            continue
        print(f"  REMOVE {iid[7:19]} {info['size']:>10} {','.join(info['refs'][:3])}")

    if DRY:
        return 0

    ok = fail = 0
    for iid in list(by_id):
        if iid in keep_ids:
            continue
        p = run(['docker', 'rmi', '-f', iid])
        if p.returncode == 0:
            ok += 1
        else:
            fail += 1
            print(f"  FAIL rmi {iid[7:19]}: {(p.stderr or '').strip()[:160]}")
    run(['docker', 'image', 'prune', '-f'])
    print(f"removed_ok={ok} removed_fail={fail}")
    print('--- docker system df ---')
    print(run(['docker', 'system', 'df']).stdout)
    print('--- kept images ---')
    q2 = run(['docker', 'images', '--format', '{{.Repository}}:{{.Tag}}\t{{.Size}}'])
    print(q2.stdout)
    return 0 if fail == 0 else 1


if __name__ == '__main__':
    sys.exit(main())
