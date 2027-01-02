#!/usr/bin/env python3
# @description 将 Git 管理的 .workbuddy/memory 记忆文档自动同步为跨 Agent 可加载副本：CodeBuddy .memories/*.mdc、WorkBuddy AI 用户级 MEMORY.md 托管块、以及仓库内 context-pack.md。
# @author Tencent Hunyuan Hy
# @date 2027-01-02 10:15:00
# @usage python3 runtime-logs/session-context/sync_memory.py [--apply] [--targets codebuddy,workbuddy,context-pack] [--recent-days 14] [--max-chars 3200]
# @dependencies 仅标准库；默认 dry-run；只写 CodeBuddy memory 目录 / WorkBuddy 用户级 MEMORY.md 托管块 / runtime-logs/session-context，不修改任何会话数据库
import argparse
import datetime
import hashlib
import json
import re
from pathlib import Path

ROOT = Path('/mnt/c/Users/abelz')
REPO = Path(__file__).resolve().parents[2]
MEMORY_DIR = REPO / '.workbuddy/memory'
OUT_DIR = Path(__file__).resolve().parent
MANIFEST = OUT_DIR / 'memory-sync-manifest.json'
PACK = OUT_DIR / 'context-pack.md'
CB_MEMORIES = ROOT / 'AppData/Local/CodeBuddyExtension/Data/Public/.memories'
# Why: WorkBuddy CN（桌面+CLI）与 WorkBuddy AI（桌面+CLI）各有一个用户级 MEMORY.md 需要写入托管块
WB_ROOTS = [ROOT / '.workbuddy-ai', ROOT / '.workbuddy']
WB_START = '<!-- AUTO-CONTEXT:START (managed by sync_memory.py, do not edit by hand) -->'
WB_END = '<!-- AUTO-CONTEXT:END -->'
SECRET_PATTERNS = [
    re.compile(r'(?i)\b(Bearer|Basic)\s+[A-Za-z0-9._~+/=-]{8,}'),
    re.compile(r'(?i)\b(gh[pousr]_[A-Za-z0-9]{20,}|github_pat_[A-Za-z0-9_]{20,}|sk-[A-Za-z0-9_-]{16,}|AKIA[0-9A-Z]{16})\b'),
    re.compile(r'(?i)-----BEGIN [A-Z ]*PRIVATE KEY-----'),
    re.compile(r'(\b[a-z][a-z0-9+.-]*://)([^/\s:@]+):([^/\s@]+)@'),
    re.compile(r'(?i)\b([A-Za-z0-9_.-]*(?:password|passwd|pwd|secret|token|api[_-]?key|apikey|access[_-]?key|private[_-]?key|client[_-]?secret|authorization|cookie)[A-Za-z0-9_.-]*)\s*[:=]\s*("[^"]*"|\'[^\']*\'|[^\s,;]+)'),
    re.compile(r'(?i)(?<![-\w/])(root|admin|gaussdb|postgres)\s*/\s*[^\s,;，；|)`"]+'),
    re.compile(r'(密码|口令|密钥|令牌)\s*(?:[:：=]\s*|为\s*|\s+)[^\s，。;；,]+'),
]


def redact(text):
    count = 0
    for pat in SECRET_PATTERNS:
        if pat.groups >= 2:
            if '://' in pat.pattern:
                text, n = pat.subn(lambda m: m.group(1) + '***:***@', text)
            elif 'password' in pat.pattern.lower():
                text, n = pat.subn(lambda m: m.group(1) + '=***', text)
            elif 'root|admin' in pat.pattern:
                text, n = pat.subn(lambda m: m.group(1) + '/***', text)
            elif '密码' in pat.pattern:
                text, n = pat.subn(lambda m: m.group(1) + '=***', text)
            else:
                text, n = pat.subn(r'\1 ***', text)
        else:
            text, n = pat.subn('***', text)
        count += n
    return text, count


def has_secret(text):
    return any(p.search(text) for p in SECRET_PATTERNS)


def smart_truncate(text, max_chars):
    """结构保留式截断：超限时在段落边界截断头部，并显式列出被舍弃部分的章节标题。

    Why: 朴素 text[:max_chars] 会把交接文档后半段（如提交记录、种子数据结论）静默截掉，
    下游 Agent 既看不到内容也不知道"还有更多"；列出被舍弃章节标题可让读者按需回源文档。
    """
    if len(text) <= max_chars:
        return text
    head = text[:max_chars]
    # Why: 回退到最后一个空行边界，避免把一行/一个标题从中间切断
    cut = head.rfind('\n\n')
    if cut > max_chars // 2:
        head = head[:cut].rstrip()
    dropped = []
    rest = text[cut:] if cut > 0 else text
    for m in re.finditer(r'^#{1,4} .*$', rest, re.M):
        dropped.append(m.group(0).strip())
    out = head + '\n\n...[truncated]'
    if dropped:
        out += ('\n\n被截断部分包含的章节（完整内容见源文档）：\n'
                + '\n'.join('- ' + d for d in dropped))
    return out


def memory_inventory():
    """全部记忆文档清单（含被日期规则排除的历史文档），仅取标题结构不取正文。

    Why: select_sources 只选近期文档，但历史交接文档（提交记录、口径纠错、脚本索引）
    对接手 Agent 仍有价值；只同步路径+章节标题，既不产生噪音也不让旧内容不可见。
    """
    items = []
    if not MEMORY_DIR.is_dir():
        return items
    for p in sorted(MEMORY_DIR.rglob('*.md')):
        if p.name.endswith('.bak') or p.name.startswith('.') or p.name == 'MEMORY.md':
            continue
        raw = p.read_text(encoding='utf-8', errors='replace').strip()
        if len(raw) < 120:
            continue
        body = re.sub(r'^<!--.*?-->\s*', '', raw, count=1, flags=re.S).strip()
        headings = [h.strip() for h in re.findall(r'^#{1,3} .*$', body, re.M)][:6]
        items.append((p.relative_to(REPO).as_posix(), headings, len(body)))
    return items


def iso_now():
    return datetime.datetime.now(datetime.timezone.utc).strftime('%Y-%m-%dT%H:%M:%S.000Z')


def select_sources(recent_days, max_docs, include_index=False):
    """Noise control: recent dated handoff docs only (optional MEMORY.md index); skip tiny/temp/backup/old-date files."""
    if not MEMORY_DIR.is_dir():
        return []
    now_ts = datetime.datetime.now().timestamp()
    today = datetime.date.today()
    cands = []
    for p in sorted(MEMORY_DIR.rglob('*.md')):
        if p.name.endswith('.bak') or p.name.startswith('.'):
            continue
        raw = p.read_text(encoding='utf-8', errors='replace').strip()
        if len(raw) < 120:
            continue
        rel = p.relative_to(REPO).as_posix()
        is_index = p.name == 'MEMORY.md'
        if is_index and not include_index:
            continue
        # 文件名带日期时以文件名日期为准（避免旧日志因 mtime 变更被误当作近期文档）
        mdate = re.match(r'^(\d{4}-\d{2}-\d{2})', p.name)
        if not is_index:
            mtime = p.stat().st_mtime
            if mdate:
                try:
                    d = datetime.date.fromisoformat(mdate.group(1))
                    if (today - d).days > recent_days:
                        continue
                except ValueError:
                    pass
            elif (now_ts - mtime) > recent_days * 86400:
                continue
        mtime = p.stat().st_mtime
        # strip HTML metadata comment, keep markdown body
        body = re.sub(r'^<!--.*?-->\s*', '', raw, count=1, flags=re.S).strip()
        if len(body) < 80:
            continue
        cands.append(dict(path=p, rel=rel, body=body, mtime=mtime, is_index=is_index,
                          digest=hashlib.sha256(raw.encode('utf-8')).hexdigest()))
    cands.sort(key=lambda x: (not x['is_index'], -x['mtime']))
    return cands[:max_docs]


def load_manifest():
    if MANIFEST.exists():
        try:
            return json.loads(MANIFEST.read_text(encoding='utf-8'))
        except Exception:
            pass
    return {'sources': {}}


def pick_mdc_id(rel, manifest, existing_ids):
    base = hashlib.sha256(('car-monit-memory-sync:' + rel).encode('utf-8')).hexdigest()[:8]
    for salt in range(100):
        cand = base if salt == 0 else hashlib.sha256(('car-monit-memory-sync:%s:%d' % (rel, salt)).encode('utf-8')).hexdigest()[:8]
        owned = any(v.get('mdc_id') == cand and k != rel for k, v in manifest.get('sources', {}).items())
        if not owned and (cand not in existing_ids or manifest.get('sources', {}).get(rel, {}).get('mdc_id') == cand):
            return cand
    raise RuntimeError('cannot allocate mdc id for ' + rel)


def build_mdc_text(src, text):
    return (
        '---\n'
        'enabled: true\n'
        'updatedAt: ' + iso_now() + '\n'
        '---\n\n'
        + text.rstrip() + '\n\n'
        + '<!-- managed-by: runtime-logs/session-context/sync_memory.py source=%s -->\n' % src
    )


def build_context_pack(sources, redact_count):
    ts = max((s['mtime'] for s in sources), default=datetime.datetime.now().timestamp())
    lines = [
        '<!--',
        '@description 跨 Agent 上下文包：由 .workbuddy/memory 最近记忆文档自动生成（已脱敏），供 CodeBuddy/WorkBuddy AI 任一 Agent 快速加载',
        '@author Tencent Hunyuan Hy',
        '@date ' + datetime.datetime.fromtimestamp(ts).strftime('%Y-%m-%d %H:%M:%S'),
        '-->',
        '',
        '# Context Pack（跨 Agent 共享）',
        '',
        '> 生成方式：`python3 runtime-logs/session-context/sync_memory.py --apply`；源：`.workbuddy/memory`（Git 管理）。',
        '> 使用：新 Agent 启动时依次阅读本文件、`MEMORY.md`、最近会话交接包与 `git log -5`。',
        '',
        '## 记忆索引',
        '',
        '- `.workbuddy/memory/MEMORY.md` — 长期事实/索引（人工维护，按需查阅）',
    ]
    for s in sources:
        desc = ''
        for line in s['body'].splitlines():
            line = line.strip()
            if line.startswith('# '):
                desc = line[2:].strip()
                break
        lines.append('- `%s`%s' % (s['rel'], (' — ' + desc) if desc else ''))
    lines += ['', '## 全部记忆文档（含历史，按需回源查阅）', '']
    extra_redact = 0
    for rel, headings, size in memory_inventory():
        hs, n = redact('\n'.join(headings))
        extra_redact += n
        lines.append('- `%s`（%d 字符）' % (rel, size))
        for h in hs.splitlines():
            lines.append('  - ' + h)
    lines += ['', '## 最新记忆摘要（按最近更新排序，节选）', '']
    for s in sources[:2]:
        lines.append('### ' + s['rel'])
        lines.append('')
        lines.append(smart_truncate(s['body'], 2200))
        lines.append('')
    return '\n'.join(lines).rstrip() + '\n', extra_redact


def update_workbuddy_memory(block_body, apply):
    results = []
    for wb_root in WB_ROOTS:
        files = sorted(wb_root.glob('user-*-personal/MEMORY.md'), key=lambda p: p.stat().st_mtime, reverse=True) if wb_root.is_dir() else []
        if not files:
            # Why: WorkBuddy CN 新账号 personal 目录可能尚无 MEMORY.md，回退到第一个 personal 目录以便首建
            pers = sorted(wb_root.glob('user-*-personal')) if wb_root.is_dir() else []
            if not pers:
                results.append((wb_root.name, None, 'no WorkBuddy personal dir found'))
                continue
            target = pers[0] / 'MEMORY.md'
            old = ''
        else:
            target = files[0]
            old = target.read_text(encoding='utf-8', errors='replace')
        new_block = WB_START + '\n' + block_body.strip() + '\n' + WB_END
        if WB_START in old and WB_END in old:
            pre = old[:old.index(WB_START)]
            post = old[old.index(WB_END) + len(WB_END):]
            new_text = pre + new_block + post
        else:
            new_text = old.rstrip() + '\n\n' + new_block + '\n'
        if apply and new_text != old:
            tmp = target.with_suffix('.md.tmp-sync')
            tmp.write_text(new_text, encoding='utf-8')
            tmp.replace(target)
        results.append((wb_root.name, target, ('updated' if new_text != old else 'unchanged')))
    return results


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--apply', action='store_true', help='write targets; default dry-run')
    ap.add_argument('--targets', default='codebuddy,workbuddy,context-pack')
    ap.add_argument('--recent-days', type=int, default=14)
    ap.add_argument('--max-docs', type=int, default=4)
    ap.add_argument('--max-chars', type=int, default=3200)
    ap.add_argument('--include-index', action='store_true', help='also sync .workbuddy/memory/MEMORY.md')
    args = ap.parse_args()
    targets = set(x.strip() for x in args.targets.split(',') if x.strip())
    sources = select_sources(args.recent_days, args.max_docs, args.include_index)
    print('selected memory docs:', [s['rel'] for s in sources])
    manifest = load_manifest()
    existing = {p.stem for p in CB_MEMORIES.glob('*.mdc')} if CB_MEMORIES.is_dir() else set()
    total_redact = 0
    new_manifest = {'updatedAt': iso_now(), 'sources': {}}
    for s in sources:
        text, n = redact(s['body'])
        total_redact += n
        if len(text) > args.max_chars:
            text = smart_truncate(text, args.max_chars)
        if has_secret(text):
            raise SystemExit('SECURITY: generated memory still matches secret pattern: ' + s['rel'])
        old = manifest.get('sources', {}).get(s['rel'], {})
        mdc_id = old.get('mdc_id') or pick_mdc_id(s['rel'], manifest, existing)
        mdc_file = CB_MEMORIES / (mdc_id + '.mdc')
        # Why: 对脱敏/截断后的正文取 sha；仅比对源 sha 会漏掉"同步逻辑升级但源未变"的重写需求
        body_sha = hashlib.sha256(text.encode('utf-8')).hexdigest()
        rec = dict(mdc_id=mdc_id, source_sha256=s['digest'], body_sha256=body_sha, bytes=len(text),
                   source_mtime=s['mtime'], mtime=s['mtime'])
        new_manifest['sources'][s['rel']] = rec
        if 'codebuddy' in targets:
            unchanged = (old.get('source_sha256') == s['digest']
                         and old.get('body_sha256') == body_sha
                         and mdc_file.exists())
            if unchanged:
                print('  [codebuddy] %s -> %s (unchanged)' % (s['rel'], mdc_file.name))
            else:
                mdc_text = build_mdc_text(s['rel'], text)
                if has_secret(mdc_text):
                    raise SystemExit('SECURITY: mdc content secret check failed')
                print('  [codebuddy] %s -> %s (write)' % (s['rel'], mdc_file.name))
                if args.apply:
                    CB_MEMORIES.mkdir(parents=True, exist_ok=True)
                    tmp = mdc_file.with_suffix('.mdc.tmp-sync')
                    tmp.write_text(mdc_text, encoding='utf-8')
                    tmp.replace(mdc_file)
        s['redacted_body'] = text
    if 'context-pack' in targets:
        # context-pack uses redacted source bodies
        pack_sources = [dict(s, body=s.get('redacted_body', s['body'])) for s in sources]
        pack, extra = build_context_pack(pack_sources, total_redact)
        total_redact += extra
        if has_secret(pack):
            raise SystemExit('SECURITY: context-pack secret check failed')
        old_pack = PACK.read_text(encoding='utf-8', errors='replace') if PACK.exists() else None
        changed = old_pack != pack
        print('  [context-pack] -> %s (%s, %d bytes)' % (PACK, 'write' if changed else 'unchanged', len(pack)))
        if changed and args.apply:
            PACK.write_text(pack, encoding='utf-8')
    if 'workbuddy' in targets:
        # concise managed block: index + paths, not full docs (noise control)
        lines = ['## 自动同步记忆索引（.workbuddy/memory）', '',
                 '- 唯一事实源：`D:\\work\\IdeaProjects\\car-monit-backend-new\\.workbuddy\\memory\\`（git 管理）',
                 '- 最近记忆文档：']
        for s in sources:
            lines.append('  - `%s`（%s）' % (s['rel'], datetime.datetime.fromtimestamp(s['mtime']).strftime('%Y-%m-%d %H:%M')))
        lines.append('- 跨 Agent 上下文包：`runtime-logs/session-context/context-pack.md`')
        lines.append('- 会话全量清单：`runtime-logs/session-context/sessions-inventory.md`')
        block, n = redact('\n'.join(lines))
        if has_secret(block):
            raise SystemExit('SECURITY: workbuddy block secret check failed')
        for home, res, status in update_workbuddy_memory(block, args.apply):
            print('  [workbuddy:%s] %s -> %s' % (home, res, status))
    # stale cleanup for managed mdc files whose source disappeared
    if 'codebuddy' in targets:
        for rel, old in manifest.get('sources', {}).items():
            if rel not in new_manifest['sources']:
                print('  [codebuddy] stale managed memory for removed source:', rel, '(left untouched in dry-run; not deleted)')
    print('redactions applied:', total_redact)
    if args.apply:
        if manifest.get('sources') == new_manifest['sources'] and manifest.get('updatedAt'):
            new_manifest['updatedAt'] = manifest['updatedAt']
        new_text = json.dumps(new_manifest, ensure_ascii=False, indent=2)
        old_text = MANIFEST.read_text(encoding='utf-8', errors='replace') if MANIFEST.exists() else None
        if new_text != old_text:
            MANIFEST.write_text(new_text, encoding='utf-8')
            print('manifest updated:', MANIFEST)
        else:
            print('manifest unchanged:', MANIFEST)


if __name__ == '__main__':
    main()
