#!/usr/bin/env python3
# @description 按 sessionId 只读抽取 CodeBuddy IDE / WorkBuddy AI 会话的「用户需求 + 助手最终回复」，过滤工具调用/推理/系统噪声并脱敏密钥，输出可跨 Agent 使用的精简上下文摘要。
# @author Tencent Hunyuan Hy
# @date 2027-01-02 10:05:00
# @usage python3 runtime-logs/session-context/build_digest.py <sessionId> [--agent auto|codebuddy|workbuddy] [--write] [--max-turns 40] [--max-chars 1500]
# @dependencies 仅标准库；只读访问 CodeBuddy history 与 .workbuddy-ai 会话库，不修改原始会话存储
import argparse
import datetime
import json
import re
import sqlite3
from pathlib import Path

ROOT = Path('/mnt/c/Users/abelz')
CB_DATA = ROOT / 'AppData/Local/CodeBuddyExtension/Data'
# Why: WorkBuddy CN（桌面+CLI）与 WorkBuddy AI（桌面+CLI）是同构的两个 home，
# 各自含 workbuddy.db(sessions) + projects/<cwd-slug>/<sid>.jsonl；摘要抽取需同时覆盖
WB_ROOTS = [
    (ROOT / '.workbuddy-ai', 'WorkBuddy AI'),
    (ROOT / '.workbuddy', 'WorkBuddy CN'),
]
OUT_DIR = Path(__file__).resolve().parent / 'digests'

WRAPPER_TAGS = ['user_info', 'rules', 'additional_data', 'system-reminder', 'identity_context', 'memories']
SECRET_PATTERNS = [
    (re.compile(r'(?i)\b(Bearer|Basic)\s+[A-Za-z0-9._~+/=-]{8,}'), r'\1 ***'),
    (re.compile(r'(?i)\b(gh[pousr]_[A-Za-z0-9]{20,}|github_pat_[A-Za-z0-9_]{20,}|sk-[A-Za-z0-9_-]{16,}|AKIA[0-9A-Z]{16})\b'), '***'),
    (re.compile(r'(?i)(-----BEGIN [A-Z ]*PRIVATE KEY-----).*?(-----END [A-Z ]*PRIVATE KEY-----)', re.S), r'\1 [REDACTED] \2'),
    (re.compile(r'(\b[a-z][a-z0-9+.-]*://)([^/\s:@]+):([^/\s@]+)@'), r'\1***:***@'),
    (re.compile(r'(?i)\b([A-Za-z0-9_.-]*(?:password|passwd|pwd|secret|token|api[_-]?key|apikey|access[_-]?key|private[_-]?key|client[_-]?secret|authorization|cookie)[A-Za-z0-9_.-]*)\s*[:=]\s*("[^"]*"|\'[^\']*\'|[^\s,;]+)'), r'\1=***'),
    (re.compile(r'(?i)(?<![-\w/])(root|admin|gaussdb|postgres)\s*/\s*[^\s,;，；|)`"]+'), r'\1/***'),
    (re.compile(r'(密码|口令|密钥|令牌)\s*(?:[:：=]\s*|为\s*|\s+)[^\s，。;；,]+'), r'\1=***'),
]
SMALLTALK_RE = re.compile(r'^(你是谁|你是|你是什么模型|你什么模型|你的每日额度是多少|你好|hi|hello)[?？。!！ ]*$', re.I)


def redact(text):
    if not text:
        return text, 0
    count = 0
    for pat, repl in SECRET_PATTERNS:
        text, n = pat.subn(repl, text)
        count += n
    return text, count


def clean_user_text(text):
    if not text:
        return ''
    m = re.search(r'<user_query>(.*?)(?:</user_query>|$)', text, re.S)
    if m:
        text = m.group(1)
    else:
        for tag in WRAPPER_TAGS:
            text = re.sub(r'<%s[^>]*>.*?</%s>' % (tag, tag), ' ', text, flags=re.S)
    text = re.sub(r'\[image:[^\]]*\]|@image:\S+', '', text)
    return re.sub(r'[ \t]+', ' ', text).strip()


def find_codebuddy_session(sid):
    dirs = []
    for top in CB_DATA.iterdir() if CB_DATA.is_dir() else []:
        ide = top / 'CodeBuddyIDE'
        if not top.is_dir() or not ide.is_dir():
            continue
        for ws in ide.iterdir():
            if not ws.is_dir() or ws.name == 'genie-cache':
                continue
            hdir = ws / 'history'
            if not hdir.is_dir():
                continue
            for proj in hdir.iterdir():
                cand = proj / sid
                if proj.is_dir() and cand.is_dir():
                    dirs.append(cand)
    if not dirs:
        return None
    return max(dirs, key=lambda d: len(list((d / 'messages').glob('*.json'))) if (d / 'messages').is_dir() else 0)


def extract_codebuddy(sid):
    sdir = find_codebuddy_session(sid)
    if not sdir:
        return None
    mdir = sdir / 'messages'
    mfiles = sorted(mdir.glob('*.json'), key=lambda p: (p.stat().st_mtime, p.name)) if mdir.is_dir() else []
    turns = []
    cur = None
    cwd = ''
    for p in mfiles:
        try:
            d = json.loads(p.read_text(encoding='utf-8'))
            inner = json.loads(d.get('message', '{}'))
        except Exception:
            continue
        role = inner.get('role') or d.get('role')
        content = inner.get('content')
        if isinstance(content, str):
            blocks = [('text', content)]
        elif isinstance(content, list):
            blocks = [(c.get('type'), c.get('text', '')) for c in content if isinstance(c, dict)]
        else:
            blocks = []
        if role == 'user':
            texts = [t for typ, t in blocks if typ == 'text']
            raw_text = '\n'.join(texts)
            if not cwd:
                m = re.search(r'Workspace Folder:\s*([^\r\n<]+)', raw_text)
                if m:
                    cwd = m.group(1).strip()
            q = clean_user_text(raw_text)
            if q:
                if cur and cur.get('q'):
                    turns.append(cur)
                cur = dict(q=q, answers=[])
        elif role == 'assistant' and cur is not None:
            texts = [t for typ, t in blocks if typ == 'text' and t]
            if texts:
                cur['answers'].append('\n'.join(texts))
    if cur and cur.get('q'):
        turns.append(cur)
    return dict(agent='CodeBuddy IDE', path=str(sdir), cwd=cwd, turns=turns)


def extract_workbuddy(sid):
    for wb_root, label in WB_ROOTS:
        data = _extract_workbuddy_root(wb_root, label, sid)
        if data is not None:
            return data
    return None


def _extract_workbuddy_root(wb_root, label, sid):
    db = wb_root / 'workbuddy.db'
    title = cwd = status = ''
    if db.exists():
        try:
            con = sqlite3.connect('file:' + str(db) + '?mode=ro', uri=True)
            row = con.execute('SELECT title,cwd,status,created_at,last_activity_at FROM sessions WHERE id=?', (sid,)).fetchone()
            if row:
                title, cwd, status = row[0] or '', row[1] or '', row[2] or ''
            con.close()
        except Exception:
            pass
    jf = next((wb_root / 'projects').glob('*/' + sid + '.jsonl'), None) if (wb_root / 'projects').is_dir() else None
    if jf is None:
        return None
    turns = []
    cur = None
    for line in jf.read_text(encoding='utf-8', errors='replace').splitlines():
        line = line.strip()
        if not line.startswith('{'):
            continue
        try:
            d = json.loads(line)
        except Exception:
            continue
        if d.get('type') != 'message':
            continue
        role = d.get('role')
        content = d.get('content')
        blocks = []
        if isinstance(content, str):
            blocks = [('text', content)]
        elif isinstance(content, list):
            for c in content:
                if isinstance(c, dict):
                    blocks.append((c.get('type'), c.get('text', '')))
        if role == 'user':
            q = clean_user_text('\n'.join(t for typ, t in blocks if typ in ('input_text', 'text')))
            if q:
                if cur and cur.get('q'):
                    turns.append(cur)
                cur = dict(q=q, answers=[])
        elif role == 'assistant' and cur is not None:
            texts = [t for typ, t in blocks if typ in ('output_text', 'text') and t]
            if texts:
                cur['answers'].append('\n'.join(texts))
    if cur and cur.get('q'):
        turns.append(cur)
    return dict(agent=label, path=str(jf), title=title, cwd=cwd, status=status, turns=turns)


def build(sid, agent, max_turns, max_chars, include_smalltalk):
    data = None
    if agent in ('auto', 'codebuddy'):
        data = extract_codebuddy(sid)
    if data is None and agent in ('auto', 'workbuddy'):
        data = extract_workbuddy(sid)
    if data is None:
        raise SystemExit('session not found: ' + sid)
    raw_turns = data['turns']
    if not raw_turns:
        return None, 0, 'empty-session'
    meaningful = [t for t in raw_turns if t['q'] and (include_smalltalk or not SMALLTALK_RE.match(t['q'].strip()))]
    if not meaningful:
        return None, 0, 'smalltalk-only'
    redact_count = 0
    if len(meaningful) > max_turns:
        head = 2 if max_turns > 2 else 0
        keep = meaningful[:head] + meaningful[-(max_turns - head):]
    else:
        keep = meaningful
    lines = [
        '<!-- @description 自动会话摘要（只读抽取用户需求+助手最终回复，已脱敏；工具/推理噪声已过滤） -->',
        '<!-- @author Tencent Hunyuan Hy -->',
        '<!-- @date %s -->' % datetime.datetime.now().strftime('%Y-%m-%d %H:%M:%S'),
        '',
        '# Session Digest: `%s`' % sid,
        '',
        '- Agent: %s' % data['agent'],
        '- Workspace: %s' % (data.get('cwd') or ''),
        '- Title: %s' % (data.get('title') or ''),
        '- Raw turns: %d, extracted turns: %d%s' % (len(raw_turns), len(keep), ' (capped)' if len(meaningful) > len(keep) else ''),
        '',
    ]
    for i, t in enumerate(keep, 1):
        q, n = redact(t['q'])
        redact_count += n
        ans = ''
        if t['answers']:
            # use last substantial assistant text; strip repetition and cap size
            cand = [a for a in t['answers'] if a.strip()] or ['']
            ans = cand[-1].strip()
            ans, n = redact(ans)
            redact_count += n
            if len(ans) > max_chars:
                ans = ans[:max_chars].rstrip() + '\n...[truncated]'
        lines.append('## Turn %d' % i)
        lines.append('')
        lines.append('**用户**：' + q.replace('\n', ' ')[:1000])
        lines.append('')
        if ans:
            lines.append('**助手（最终）**：')
            lines.append('')
            lines.append(ans)
            lines.append('')
    body = '\n'.join(lines).rstrip() + '\n'
    return body, redact_count, 'ok'


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('session_id')
    ap.add_argument('--agent', choices=['auto', 'codebuddy', 'workbuddy'], default='auto')
    ap.add_argument('--write', action='store_true')
    ap.add_argument('--max-turns', type=int, default=40)
    ap.add_argument('--max-chars', type=int, default=1500)
    ap.add_argument('--include-smalltalk', action='store_true')
    args = ap.parse_args()
    body, n_redact, status = build(args.session_id, args.agent, args.max_turns, args.max_chars, args.include_smalltalk)
    print('session=%s status=%s redactions=%d' % (args.session_id, status, n_redact))
    if body is None:
        raise SystemExit(2)
    if args.write:
        OUT_DIR.mkdir(parents=True, exist_ok=True)
        date = datetime.datetime.now().strftime('%Y%m%d')
        out = OUT_DIR / ('%s-%s.md' % (date, args.session_id[:8]))
        out.write_text(body, encoding='utf-8')
        print('written:', out, len(body), 'bytes')
    else:
        print('--- preview (first 1200 chars) ---')
        print(body[:1200])


if __name__ == '__main__':
    main()
