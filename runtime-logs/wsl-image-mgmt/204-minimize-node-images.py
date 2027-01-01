#!/usr/bin/env python3
# -*- coding: utf-8 -*-
# @description kind 三节点按节点最小镜像集清理：每个节点仅保留该节点当前 Pod（含 init）引用的镜像 + pause + local-path-helper
#              + digest 引用的 cilium 组件（operator 可能重调度），其余镜像（CNCF 缩容栈、旧版本、其它节点专用镜像）全部 crictl rmi 删除；
#              删除后为每个节点输出 containerd 占用变化与保留清单。
# @author Tencent Hunyuan Hy
# @date 2027-01-01 21:15:00
# @usage python3 runtime-logs/wsl-image-mgmt/204-minimize-node-images.py [--dry-run]
# @dependencies WSL docker/kubectl，三节点 containerd；已确认镜像已全部推送本地 registry（202）并配置 mirror（201）
import json
import subprocess
import sys

DRY = '--dry-run' in sys.argv
CTX = 'kind-cilium-lab'
NODES = ['cilium-lab-control-plane', 'cilium-lab-worker', 'cilium-lab-worker2']
# digest 引用镜像无法通过 Docker push 保持 index digest，保留在各节点（cilium/envoy 为 DaemonSet 各节点都要跑，operator 允许重调度）
DIGEST_KEEP_REPOS = {'quay.io/cilium/cilium', 'quay.io/cilium/cilium-envoy', 'quay.io/cilium/operator-generic'}
EXTRA_KEEP_SUBSTR = ('/pause:', ':pause:', 'local-path-helper')


def run(cmd, check=False):
    p = subprocess.run(cmd, capture_output=True, text=True)
    if check and p.returncode != 0:
        raise RuntimeError(f"cmd failed: {' '.join(cmd)}\n{p.stderr[:400]}")
    return p


def norm_ref(ref):
    base = ref.split('@')[0]
    first, sep, rest = base.partition('/')
    if sep and ('.' in first or ':' in first or first == 'localhost'):
        host, path = first, rest
    else:
        host, path = 'docker.io', base
    if host == 'docker.io' and '/' not in path.split(':')[0]:
        path = 'library/' + path
    return f"{host}/{path}"


def node_pod_images(node):
    p = run(['kubectl', '--context', CTX, 'get', 'pods', '-A', '--field-selector', f'spec.nodeName={node}', '-o', 'json'], check=True)
    d = json.loads(p.stdout)
    needed = set()
    for it in d.get('items', []):
        if it.get('status', {}).get('phase') in ('Succeeded', 'Failed'):
            continue
        spec = it.get('spec') or {}
        for c in (spec.get('containers') or []) + (spec.get('initContainers') or []):
            if c.get('image'):
                needed.add(norm_ref(c['image']))
    return needed


def node_images(node):
    p = run(['docker', 'exec', node, 'crictl', 'images', '-o', 'json'])
    if p.returncode != 0:
        return []
    try:
        return json.loads(p.stdout).get('images', [])
    except Exception:
        return []


def du_containerd(node):
    p = run(['docker', 'exec', node, 'sh', '-c', 'du -sh /var/lib/containerd 2>/dev/null'])
    return (p.stdout or '').split('\t')[0].strip() or '?'


def main():
    summary = {}
    for node in NODES:
        needed = node_pod_images(node)
        imgs = node_images(node)
        keep, remove = [], []
        for img in imgs:
            iid = img.get('id')
            tags = img.get('repoTags') or []
            digs = img.get('repoDigests') or []
            keep_it = False
            for vendored in list(tags):
                vr = norm_ref(vendored)
                if vr in needed:
                    keep_it = True
                    break
            if not keep_it:
                for d in digs:
                    base = d.split('@')[0]
                    if norm_ref(base) in needed:
                        keep_it = True
                        break
            for vendored in list(tags) + list(digs):
                if any(s in vendored for s in EXTRA_KEEP_SUBSTR):
                    keep_it = True
                    break
                base = vendored.split(':')[0].split('@')[0]
                if base in DIGEST_KEEP_REPOS:
                    keep_it = True
                    break
            entry = {'id': iid, 'tags': tags, 'digests': digs, 'size': img.get('size')}
            (keep if keep_it else remove).append(entry)
        before = du_containerd(node)
        print(f"=== {node} images={len(imgs)} keep={len(keep)} remove={len(remove)} containerd_before={before}")
        for e in keep:
            print(f"  KEEP {e['id'][:19]} {','.join(e['tags'][:2]) or (e['digests'][:1] or ['?'])[0]}")
        if not DRY:
            removed_ok = removed_fail = 0
            for e in remove:
                p = run(['docker', 'exec', node, 'crictl', 'rmi', e['id']])
                if p.returncode == 0:
                    removed_ok += 1
                else:
                    removed_fail += 1
                    print(f"  FAIL rmi {e['id'][:19]} {e['tags'][:1]} : {(p.stderr or '').strip()[:120]}")
            run(['docker', 'exec', node, 'sh', '-c', 'ctr -n k8s.io content prune references >/dev/null 2>&1 || true'])
            after = du_containerd(node)
            print(f"  removed_ok={removed_ok} removed_fail={removed_fail} containerd_after={after}")
            summary[node] = {'before': before, 'after': after, 'removed': removed_ok, 'failed': removed_fail,
                             'keep_remaining': len(node_images(node))}
    if not DRY:
        print('SUMMARY:', json.dumps(summary, ensure_ascii=False))


if __name__ == '__main__':
    main()
