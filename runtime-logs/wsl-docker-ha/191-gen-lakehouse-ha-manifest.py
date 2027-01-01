#!/usr/bin/env python3
# -*- coding: utf-8 -*-
# @description 由 50-lakehouse-single.yaml 生成 50-lakehouse-ha.yaml（三类 Deployment 副本 1→2，并追加 3 个 PDB）
# @author Tencent Hunyuan Hy
# @date 2027-01-02 17:00:00
# @usage python3 191-gen-lakehouse-ha-manifest.py
import pathlib

kdir = pathlib.Path('/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/k8s')
src = (kdir / '50-lakehouse-single.yaml').read_text(encoding='utf-8')
ha = src
ha = ha.replace(
    '# @description kind Lakehouse 单机部署：Iceberg REST x1 + ingest x1 + api x1（全部固定 cilium-lab-worker 复用 RWO warehouse PVC）',
    '# @description kind Lakehouse 高可用部署：Iceberg REST x2 + ingest x2 + api x2 + PDB（应用层多副本，仍固定 cilium-lab-worker 复用 RWO warehouse PVC）')
ha = ha.replace(
    '# @usage kubectl --context kind-cilium-lab apply -f 50-lakehouse-common.yaml -f 50-lakehouse-single.yaml',
    '# @usage kubectl --context kind-cilium-lab apply -f 50-lakehouse-common.yaml -f 50-lakehouse-ha.yaml')
ha = ha.replace('  replicas: 1\n', '  replicas: 2\n')
blocks = []
for app in ('lakehouse-iceberg-rest', 'lakehouse-ingest', 'lakehouse-api'):
    blocks.append(
        '---\n'
        'apiVersion: policy/v1\n'
        'kind: PodDisruptionBudget\n'
        'metadata:\n'
        f'  name: {app}-pdb\n'
        '  namespace: lakehouse\n'
        'spec:\n'
        '  minAvailable: 1\n'
        '  selector:\n'
        '    matchLabels:\n'
        f'      app: {app}\n')
out = ha.rstrip('\n') + '\n' + ''.join(blocks)
(kdir / '50-lakehouse-ha.yaml').write_text(out, encoding='utf-8', newline='\n')
print('written', kdir / '50-lakehouse-ha.yaml', len(out))
