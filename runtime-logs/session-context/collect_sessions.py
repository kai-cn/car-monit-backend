#!/usr/bin/env python3
# @description 汇总本机 CodeBuddy IDE 与 WorkBuddy AI 全部会话元数据，输出统一清单（Markdown + JSON），供跨 agent 上下文查阅。
# @author Tencent Hunyuan Hy
# @date 2027-01-02 10:10:00
# @usage python3 runtime-logs/session-context/collect_sessions.py（WSL 下读取 /mnt/c 路径，只读扫描）
# @dependencies 仅标准库；读取 CodeBuddy IDE history/index.json 与 codebuddy-sessions.vscdb、WorkBuddy AI workbuddy.db
"""Collect session metadata from local CodeBuddy IDE and WorkBuddy AI stores (read-only)."""
import datetime
import json
import os
import re
import sqlite3
from pathlib import Path

USER_HOME = Path.home()
# WSL path mount; on Windows run with python and adjust these roots if needed
ROOT = Path('/mnt/c/Users/abelz')
CB_DATA = ROOT / 'AppData/Local/CodeBuddyExtension/Data'
CB_DB = ROOT / 'AppData/Roaming/CodeBuddy CN/codebuddy-sessions.vscdb'
# Why: WorkBuddy CN（桌面+CLI 共用 ~/.workbuddy）与 WorkBuddy AI（共用 ~/.workbuddy-ai）同构，需同时扫描
WB_DBS = [
    (ROOT / '.workbuddy-ai/workbuddy.db', 'WorkBuddy AI'),
    (ROOT / '.workbuddy/workbuddy.db', 'WorkBuddy CN'),
]
OUT_DIR = Path(__file__).resolve().parent


def fmt(ts):
    if not ts:
        return ''
    if ts > 1e11:  # WorkBuddy AI stores epoch milliseconds
        ts = ts / 1000.0
    return datetime.datetime.fromtimestamp(ts).strftime('%Y-%m-%d %H:%M')


def load_cb_titles():
    titles = {}
    if CB_DB.exists():
        try:
            con = sqlite3.connect('file:' + str(CB_DB) + '?mode=ro', uri=True)
            for k, v in con.execute("SELECT key,value FROM ItemTable WHERE key LIKE 'session:%'"):
                try:
                    titles[k.split(':', 1)[1]] = json.loads(v.decode('utf-8', errors='replace'))
                except Exception:
                    pass
            con.close()
        except Exception as exc:
            print('warn codebuddy-sessions db:', exc)
    return titles


def first_user_query_and_ws(mfiles):
    q, wpath = '', ''
    for p in sorted(mfiles, key=lambda x: x.stat().st_mtime)[:6]:
        try:
            d = json.loads(p.read_text(encoding='utf-8'))
            inner = json.loads(d.get('message', '{}'))
            role = inner.get('role') or d.get('role')
            c = inner.get('content')
            if isinstance(c, str):
                text = c
            elif isinstance(c, list):
                text = '\n'.join(x.get('text', '') for x in c if isinstance(x, dict) and x.get('type') == 'text')
            else:
                text = ''
            if role == 'user':
                m = re.search(r'Workspace Folder:\s*([^\r\n<]+)', text)
                if m and not wpath:
                    wpath = m.group(1).strip()
                m = re.search(r'<user_query>(.*?)(?:</user_query>|$)', text, re.S)
                if not q:
                    q = (m.group(1) if m else text).strip()
                if q and wpath:
                    break
        except Exception:
            pass
    return q.replace('\n', ' ')[:120], wpath


def scan_codebuddy():
    titles = load_cb_titles()
    recs = []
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
                if not proj.is_dir():
                    continue
                for sdir in proj.iterdir():
                    if not sdir.is_dir():
                        continue
                    mdir = sdir / 'messages'
                    mfiles = list(mdir.glob('*.json')) if mdir.is_dir() else []
                    mts = [p.stat().st_mtime for p in mfiles]
                    first = min(mts) if mts else sdir.stat().st_mtime
                    last = max(mts) if mts else sdir.stat().st_mtime
                    q, wpath = first_user_query_and_ws(mfiles) if mfiles else ('', '')
                    recs.append(dict(id=sdir.name, top=top.name, ws=ws.name, proj=proj.name,
                                     messages=len(mfiles), first=first, last=last, query=q, ws_path=wpath))
    by = {}
    for r in recs:
        old = by.get(r['id'])
        if old is None or (r['messages'], r['last']) > (old['messages'], old['last']):
            by[r['id']] = r
    out = []
    for r in sorted(by.values(), key=lambda x: x['last'], reverse=True):
        td = titles.get(r['id'], {})
        title = re.sub(r'[\r\n]+', ' ', td.get('title') or r['query'] or '').strip()[:120]
        cwd = td.get('cwd') or r['ws_path'] or r['ws']
        out.append(dict(
            agent='CodeBuddy IDE',
            id=r['id'],
            title=title,
            cwd=cwd,
            status=td.get('status', ''),
            first=fmt(r['first']),
            last=fmt(r['last']),
            messages=r['messages'],
            store='CodeBuddyExtension/Data/.../history/%s/%s' % (r['proj'], r['id']),
        ))
    return recs, out


def scan_workbuddy():
    out = []
    for wb_db, label in WB_DBS:
        if not wb_db.exists():
            continue
        rel = str(wb_db.relative_to(ROOT))
        try:
            con = sqlite3.connect('file:' + str(wb_db) + '?mode=ro', uri=True)
            con.row_factory = sqlite3.Row
            rows = con.execute(
                'SELECT id,cwd,title,custom_title,status,created_at,updated_at,last_activity_at,model '
                'FROM sessions ORDER BY COALESCE(last_activity_at, updated_at, created_at) DESC'
            ).fetchall()
            for r in rows:
                out.append(dict(
                    agent=label,
                    id=r['id'],
                    title=re.sub(r'[\r\n]+', ' ', r['custom_title'] or r['title'] or '').strip()[:120],
                    cwd=r['cwd'] or '',
                    status=r['status'] or '',
                    first=fmt(r['created_at']),
                    last=fmt(r['last_activity_at'] or r['updated_at']),
                    messages='',
                    model=r['model'] or '',
                    store='%s sessions + projects/<cwd>/%s.jsonl' % (rel, r['id']),
                ))
            con.close()
        except Exception as exc:
            print('warn %s db:' % label, exc)
    return out


def main():
    raw_cb, cb = scan_codebuddy()
    wb = scan_workbuddy()
    cb_nonempty = [s for s in cb if s['messages'] > 0]
    cb_empty = [s for s in cb if s['messages'] == 0]
    payload = dict(generated_at=fmt(datetime.datetime.now().timestamp()),
                   codebuddy=dict(total_raw_dirs=len(raw_cb), unique=len(cb),
                                  nonempty=len(cb_nonempty), empty=len(cb_empty), sessions=cb),
                   workbuddy=dict(total=len(wb),
                                  by_agent={a: sum(1 for s in wb if s['agent'] == a) for a in ('WorkBuddy AI', 'WorkBuddy CN')},
                                  sessions=wb))
    (OUT_DIR / 'sessions-index.json').write_text(json.dumps(payload, ensure_ascii=False, indent=2), encoding='utf-8')

    lines = []
    lines.append('<!--')
    lines.append('@description 本机会话清单（CodeBuddy IDE + WorkBuddy AI），由 runtime-logs/session-context/collect_sessions.py 生成')
    lines.append('@author Tencent Hunyuan Hy')
    lines.append('@date ' + payload['generated_at'])
    lines.append('-->')
    lines.append('')
    lines.append('# CodeBuddy / WorkBuddy AI 会话清单（' + payload['generated_at'] + '）')
    lines.append('')
    lines.append('## 1. CodeBuddy IDE')
    lines.append('')
    lines.append('- 原始历史目录 %d 个，按 sessionId 去重后 %d 个：有内容 %d 个，空白占位 %d 个（0 条消息，多为切项目/空会话）。' % (
        len(raw_cb), len(cb), len(cb_nonempty), len(cb_empty)))
    lines.append('- 存储：`C:\\Users\\abelz\\AppData\\Local\\CodeBuddyExtension\\Data\\...\\CodeBuddyIDE\\...\\history\\<projHash>\\<sessionId>\\`，元数据/标题在 `C:\\Users\\abelz\\AppData\\Roaming\\CodeBuddy CN\\codebuddy-sessions.vscdb`。')
    lines.append('')
    lines.append('| # | sessionId | 时间 | 消息数 | 工作区 | 标题/首条需求 |')
    lines.append('|---|---|---|---:|---|---|')
    for i, s in enumerate(cb_nonempty, 1):
        lines.append('| %d | `%s` | %s ~ %s | %d | %s | %s |' % (
            i, s['id'], s['first'], s['last'], s['messages'], s['cwd'], s['title'].replace('|', '\\|')))
    lines.append('')
    lines.append('空白占位会话（无消息，不参与上下文同步）：' + ', '.join('`%s`' % s['id'] for s in cb_empty))
    lines.append('')
    lines.append('## 2. WorkBuddy（AI / CN，桌面与 CLI 共用同一 home）')
    lines.append('')
    wb_ai = [s for s in wb if s['agent'] == 'WorkBuddy AI']
    wb_cn = [s for s in wb if s['agent'] == 'WorkBuddy CN']
    lines.append('- WorkBuddy AI（`~/.workbuddy-ai`）共 %d 个会话；WorkBuddy CN（`~/.workbuddy`）共 %d 个会话。' % (len(wb_ai), len(wb_cn)))
    lines.append('- 来源：各自 home 下 `workbuddy.db` 的 `sessions` 表；对话正文在 `projects/<cwd>/<sessionId>.jsonl`（桌面端与 CLI 端共用）。')
    lines.append('- 另有 `.workbuddy-ai/workspace/sessions/<uuid>` 为文件修改快照/回滚目录，不是聊天会话。')
    lines.append('')
    lines.append('| # | 版本 | sessionId | 时间 | 状态 | 工作区 | 标题 |')
    lines.append('|---|---|---|---|---|---|---|')
    for i, s in enumerate(wb, 1):
        lines.append('| %d | %s | `%s` | %s ~ %s | %s | %s | %s |' % (
            i, s['agent'], s['id'], s['first'], s['last'], s['status'], s['cwd'], s['title'].replace('|', '\\|')))
    lines.append('')
    lines.append('## 3. 说明')
    lines.append('')
    lines.append('- 统计口径：`messages` 为 CodeBuddy 历史消息 JSON 文件数（含工具调用/推理，不等于用户提问数）；WorkBuddy 的 `messages` 字段为空（未逐文件统计）。')
    lines.append('- 同一 sessionId 在旧/新项目 hash 下各有一份历史时按消息数最多/最后更新时间去重；不删除原始历史目录。')
    (OUT_DIR / 'sessions-inventory.md').write_text('\n'.join(lines) + '\n', encoding='utf-8')
    print('codebuddy raw=%d unique=%d nonempty=%d empty=%d; workbuddy=%d' % (
        len(raw_cb), len(cb), len(cb_nonempty), len(cb_empty), len(wb)))
    print('written:', OUT_DIR / 'sessions-inventory.md', OUT_DIR / 'sessions-index.json')


if __name__ == '__main__':
    main()
