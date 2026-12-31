#!/usr/bin/env python3
# @description 会话上下文自动化工具的安全/脱敏与噪音控制自检（不写任何 App 会话库；仅校验函数行为）
# @author Tencent Hunyuan Hy
# @date 2027-01-01 00:50:00
# @usage python3 runtime-logs/session-context/test_controls.py
import importlib.util
import re
from pathlib import Path

HERE = Path(__file__).resolve().parent


def load(name):
    spec = importlib.util.spec_from_file_location(name, HERE / (name + '.py'))
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


def main():
    ed = load('build_digest')
    sm = load('sync_memory')

    # 1) redaction unit test (fake secrets only)
    fake = ('PGPASSWORD=pg-test-2026 root/root admin/Admin@2025- 密码：OpenGauss@123 '
            'Authorization: Bearer abcdefghijklmnop https://user:pass@host/x ruoyi-admin/pom.xml /root/.ssh/config')
    for mod in (ed, sm):
        red, n = mod.redact(fake) if mod is sm else (mod.redact(fake)[0], mod.redact(fake)[1])
        assert n > 0, 'no redactions applied'
        for leak in ('pg-test-2026', 'root/root', 'Admin@2025-', 'OpenGauss@123', 'abcdefghijklmnop', 'user:pass'):
            assert leak not in red, (mod.__name__, leak, red)
        assert 'ruoyi-admin/pom.xml' in red, 'over-redacted path ruoyi-admin/pom.xml: ' + red
        assert '/root/.ssh/config' in red, 'over-redacted path /root/.ssh/config: ' + red
        assert '***' in red
    # Chinese password label
    red2, n2 = sm.redact('密码：Secret123 和 密钥=abc456')
    assert 'Secret123' not in red2 and 'abc456' not in red2 and n2 >= 2, (red2, n2)
    print('[PASS] secret redaction (tokens, password/账号/URL/Bearer, Chinese labels; paths not over-redacted)')

    # 2) noise filter tests
    body, n, status = ed.build('6bfc7a7e58234e9d876f8726f7f6fd1a', 'auto', 5, 100, False)
    assert body is None and status == 'empty-session', status
    body, n, status = ed.build('a501adf731df486eb79e578c5716f7a0', 'auto', 5, 100, False)
    assert body is None and status == 'smalltalk-only', status
    body, n, status = ed.build('90b31f87e6ab456ea6ff5ad2e7a7d2ad', 'auto', 5, 120, False)
    assert status == 'ok' and body is not None
    turns = re.findall(r'^## Turn \d+', body, re.M)
    assert len(turns) <= 5, turns
    # no duplicate consecutive prompts from cap slicing
    qs = re.findall(r'^\*\*用户\*\*：(.*)$', body, re.M)
    assert len(qs) == len(set(qs)), 'duplicated turns after cap'
    # tool-call/reasoning noise excluded
    assert 'toolCallId' not in body and '"type":"reasoning"' not in body
    print('[PASS] noise control (empty/smalltalk skipped, turn cap without duplicates, tool/reasoning text excluded)')

    # 3) WorkBuddy AI digest
    body, n, status = ed.build('3d1c21b4-b3d4-4ee4-9b1a-3a38039151f3', 'auto', 3, 150, False)
    assert status == 'ok' and body is not None and 'WorkBuddy AI' in body
    assert 'toolCallId' not in body
    print('[PASS] WorkBuddy AI session digest extraction')

    # 4) sync_memory source selection / noise control
    sources = sm.select_sources(recent_days=14, max_docs=4)
    rels = [s['rel'] for s in sources]
    assert any(r.endswith('2026-12-29.md') for r in rels), rels
    assert not any(r.endswith('MEMORY.md') for r in rels), rels
    assert not any(r.endswith('2026-11-23.md') for r in rels), rels
    assert not any(r.endswith('2026-11-30.md') for r in rels), rels
    assert len(sources) <= 4
    # redaction audit on recent docs + optional MEMORY.md index
    for s in sm.select_sources(recent_days=14, max_docs=4, include_index=True):
        body_s, cnt = sm.redact(s['body'])
        assert not sm.has_secret(body_s), 'secret pattern remains in ' + s['rel']
        for leak in ('Admin@2025-', 'root/root', 'OpenGauss@123'):
            assert leak not in body_s, (s['rel'], leak)
    print('[PASS] sync_memory noise filter (recent docs only, old docs skipped) & redaction audit:', rels)

    print('ALL SECURITY/NOISE TESTS PASSED')


if __name__ == '__main__':
    main()
