#!/usr/bin/env python3
# -*- coding: utf-8 -*-
# @description 把 kind 集群全部工作负载引用的镜像推送一份到本地 registry（单副本镜像源）：
#              宿主 Docker 缺失时优先从 kind 节点 ctr export；节点 content 不完整/导出失败时从上游（或 k8s.m.daocloud.io 镜像源）重新拉取到宿主再 push；
#              按镜像源主机规范化仓库路径（docker.io：library/ 或 namespace/repo；其它 host 去掉主机名），校验 push 后 digest。
# @author Tencent Hunyuan Hy
# @date 2027-01-01 20:30:00
# @usage python3 runtime-logs/wsl-image-mgmt/202-push-images-registry.py [--dry-run]
# @dependencies WSL docker/kubectl/ctr（kind 节点内），本地 registry localhost:5000，网络镜像源（docker.io/quay/ghcr/kyverno/ecr/daocloud k8s）
import json
import os
import subprocess
import sys
from pathlib import Path

DRY = '--dry-run' in sys.argv
CTX = 'kind-cilium-lab'
NODES = ['cilium-lab-control-plane', 'cilium-lab-worker', 'cilium-lab-worker2']
REG = 'localhost:5000'
OUT = Path('/tmp/registry-pushed.json')
K8S_MIRROR = 'k8s.m.daocloud.io'


def run(cmd, check=False, timeout=None):
    p = subprocess.run(cmd, capture_output=True, text=True, timeout=timeout)
    if check and p.returncode != 0:
        raise RuntimeError(f"cmd failed ({p.returncode}): {' '.join(cmd)}\n{p.stderr[:500]}")
    return p


def split_ref(ref):
    digest = None
    base = ref
    if '@' in ref:
        base, digest = ref.split('@', 1)
    first, sep, rest = base.partition('/')
    if sep and ('.' in first or ':' in first or first == 'localhost'):
        host, path = first, rest
    else:
        host, path = 'docker.io', base
    if ':' in path.split('/')[-1]:
        repo, tag = path.rsplit(':', 1)
    else:
        repo, tag = path, 'latest'
    if host == 'docker.io' and '/' not in repo:
        repo = 'library/' + repo
    return host, repo, tag, digest


def collect_refs():
    refs = set()
    for kind in ('deploy', 'sts', 'ds', 'job', 'cronjob', 'pods'):
        p = run(['kubectl', '--context', CTX, 'get', kind, '-A', '-o', 'json'])
        if p.returncode != 0:
            continue
        d = json.loads(p.stdout)
        for it in d.get('items', []):
            specs = [(it.get('spec') or {})] if kind == 'pods' else [((it.get('spec') or {}).get('template') or {}).get('spec') or {}]
            for s in specs:
                for c in (s.get('containers') or []) + (s.get('initContainers') or []):
                    if c.get('image'):
                        refs.add(c['image'])
    refs.add('registry.k8s.io/pause:3.10')
    refs.add('docker.io/kindest/local-path-helper:v20241212-8ac705d0')
    return sorted(refs)


def node_image_id(node, repo, tag):
    p = run(['docker', 'exec', node, 'crictl', 'images', '-o', 'json'])
    if p.returncode != 0:
        return None
    try:
        d = json.loads(p.stdout)
    except Exception:
        return None
    for img in d.get('images', []):
        for t in img.get('repoTags', []) or []:
            if t == f"{repo}:{tag}" or t.endswith('/' + repo + ':' + tag):
                iid = (img.get('id') or '').replace('sha256:', '')
                return iid[:12] or None
    return None


def host_has_image(ref):
    base = ref.split('@')[0]
    for cand in (base, base.replace('docker.io/', '')):
        p = run(['docker', 'image', 'inspect', '--format', '{{.Id}}', cand])
        if p.returncode == 0 and p.stdout.strip():
            return cand, p.stdout.strip()
    return None, None


def export_from_node(node, host, repo, tag):
    ref = f"{host}/{repo}:{tag}"
    tmp_node = f'/tmp/reg-export-{os.getpid()}.tar'
    tmp_host = f'/tmp/reg-export-{os.getpid()}.tar'
    p = run(['docker', 'exec', node, 'ctr', '-n', 'k8s.io', 'images', 'export', tmp_node, ref])
    if p.returncode != 0:
        p2 = run(['docker', 'exec', node, 'ctr', '-n', 'k8s.io', 'images', 'export', tmp_node, f"{repo}:{tag}"])
        if p2.returncode != 0:
            run(['docker', 'exec', node, 'rm', '-f', tmp_node])
            return None, (p.stderr or p2.stderr)[-250:]
    cp = run(['docker', 'cp', f'{node}:{tmp_node}', tmp_host])
    if cp.returncode != 0:
        run(['docker', 'exec', node, 'rm', '-f', tmp_node])
        return None, cp.stderr[-250:]
    ld = run(['docker', 'load', '-i', tmp_host])
    run(['rm', '-f', tmp_host])
    run(['docker', 'exec', node, 'rm', '-f', tmp_node])
    if ld.returncode != 0:
        return None, ld.stderr[-250:]
    cand, iid = host_has_image(f"{host}/{repo}:{tag}")
    if not cand:
        cand, iid = host_has_image(f"{repo}:{tag}")
    return (cand, iid) if cand else (None, 'load ok but image not found by name')


def pull_upstream(host, repo, tag, digest, expected_id):
    """从上游拉取到宿主 Docker；registry.k8s.io 用 daocloud k8s 镜像源替换（无 v2 直连）。返回 (ref, image_id, detail)"""
    candidates = []
    if host == 'registry.k8s.io':
        candidates.append(f"{K8S_MIRROR}/{repo}:{tag}")
    if host == 'docker.io':
        candidates.append(f"{repo}:{tag}")
        candidates.append(f"docker.io/{repo}:{tag}")
    else:
        candidates.append(f"{host}/{repo}:{tag}")
    if digest:
        candidates.append(f"{host}/{repo}@{digest}")
    details = []
    for cand in candidates:
        try:
            p = run(['docker', 'pull', '--platform', 'linux/amd64', cand], timeout=300)
        except subprocess.TimeoutExpired:
            details.append(f"{cand}: timeout")
            continue
        if p.returncode != 0:
            details.append(f"{cand}: {(p.stderr or '').strip().splitlines()[-1:]}")
            continue
        q = run(['docker', 'image', 'inspect', '--format', '{{.Id}}', cand])
        iid = q.stdout.strip() if q.returncode == 0 else ''
        short = iid.replace('sha256:', '')[:12]
        if expected_id and short and short != expected_id:
            details.append(f"{cand}: id mismatch {short}!={expected_id}")
            # 内容不一致则不采用
            continue
        return cand, iid, f"pulled premise ok"
    return None, None, '; '.join(str(x) for x in details)[:400]


def main():
    refs = collect_refs()
    print(f"collected_refs={len(refs)}", flush=True)
    plan = {}
    for r in refs:
        host, repo, tag, digest = split_ref(r)
        key = f"{repo}:{tag}"
        if key in plan and plan[key]['source_ref'] != r:
            print(f"COLLISION {key}: {plan[key]['source_ref']} vs {r}")
            return 2
        plan[key] = {'source_ref': r, 'host': host, 'repo': repo, 'tag': tag,
                     'digest': digest, 'local_ref': f"{REG}/{repo}:{tag}"}
    if DRY:
        for k in sorted(plan):
            print(f"  {plan[k]['source_ref']} -> {plan[k]['local_ref']}")
        return 0

    results, failures, digest_mismatch = [], [], []
    for i, key in enumerate(sorted(plan), 1):
        ent = plan[key]
        ref = ent['source_ref']
        local_ref = ent['local_ref']
        expected_id = None
        for n in NODES:
            expected_id = node_image_id(n, ent['repo'] if ent['host'] == 'docker.io' else f"{ent['host']}/{ent['repo']}", ent['tag'])
            if expected_id:
                break
        src, src_id = host_has_image(ref)
        source = 'host'
        if not src:
            for n in NODES:
                if node_image_id(n, ent['repo'] if ent['host'] == 'docker.io' else f"{ent['host']}/{ent['repo']}", ent['tag']):
                    src, src_id = export_from_node(n, ent['host'], ent['repo'], ent['tag'])
                    if src:
                        source = f'export:{n}'
                        break
        if not src:
            cand, iid, detail = pull_upstream(ent['host'], ent['repo'], ent['tag'], ent['digest'], expected_id)
            if cand:
                src, src_id, source = cand, iid, 'pull_upstream'
            else:
                failures.append({'ref': ref, 'stage': 'acquire', 'detail': detail})
                print(f"[{i}/{len(plan)}] FAIL acquire {ref} : {detail[:160]}", flush=True)
                continue
        q = run(['docker', 'image', 'inspect', '--format', '{{.Id}}', local_ref])
        if q.returncode == 0 and src_id and q.stdout.strip() != src_id:
            failures.append({'ref': ref, 'stage': 'local_ref_conflict', 'detail': f"{local_ref} different id"})
            print(f"[{i}/{len(plan)}] FAIL conflict {ref}", flush=True)
            continue
        run(['docker', 'tag', src, local_ref], check=True)
        p = run(['docker', 'push', local_ref], timeout=600)
        if p.returncode != 0:
            failures.append({'ref': ref, 'stage': 'push', 'detail': (p.stderr or '')[-300:]})
            print(f"[{i}/{len(plan)}] FAIL push {ref} : {(p.stderr or '')[-160:]}", flush=True)
            continue
        pushed_digest = None
        for line in p.stdout.splitlines():
            if 'digest:' in line:
                pushed_digest = line.split('digest:', 1)[1].strip()
        status = 'pushed'
        if ent['digest'] and pushed_digest and ent['digest'].startswith('sha256:') and pushed_digest != ent['digest']:
            # Docker push 生成单架构 manifest digest，与原始多架构 index digest 不同；digest 引用镜像保留节点本地副本，不走 registry
            status = 'digest_mismatch_keep_local'
            digest_mismatch.append({'ref': ref, 'expected': ent['digest'], 'pushed': pushed_digest})
        results.append({'ref': ref, 'local_ref': local_ref, 'source': source, 'status': status,
                        'pushed_digest': pushed_digest, 'expected_digest': ent['digest'], 'image_id': src_id})
        print(f"[{i}/{len(plan)}] {ref} -> {local_ref} {status} src={source} digest={pushed_digest}", flush=True)

    try:
        OUT.write_text(json.dumps({'results': results, 'failures': failures, 'digest_mismatch': digest_mismatch}, ensure_ascii=False, indent=2), encoding='utf-8')
    except Exception as exc:
        print('WARN write', exc)
    print(f"pushed={sum(1 for r in results if r['status']=='pushed')} digest_mismatch_keep_local={len(digest_mismatch)} failures={len(failures)}")
    if failures:
        print('FAILURES:', json.dumps(failures, ensure_ascii=False, indent=1)[:2000])
    if digest_mismatch:
        print('DIGEST_MISMATCH_KEEP_LOCAL:', json.dumps(digest_mismatch, ensure_ascii=False, indent=1)[:1500])
    return 0 if not failures else 1


if __name__ == '__main__':
    sys.exit(main())
