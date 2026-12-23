/**
 * 登录后使用浏览器 cookie token 调用 backend 两个接口，输出真实返回。
 */
'use strict'
const { chromium } = require('playwright-core')
const { execFileSync } = require('child_process')

function redisGet(key) {
  const out = execFileSync('wsl.exe', ['-d', 'openEuler-24.03-LTS-SP4', '--', 'docker', 'exec', 'redis-single', 'redis-cli', 'get', key], { encoding: 'utf8' })
  const raw = out.trim()
  try { const p = JSON.parse(raw); return typeof p === 'string' ? p : String(p) } catch (e) { return raw.replace(/^"|"$/g, '') }
}

;(async () => {
  const browser = await chromium.launch({ executablePath: 'C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe', headless: true })
  const context = await browser.newContext({ viewport: { width: 1400, height: 900 } })
  const page = await context.newPage()
  let cap = null
  page.on('response', async r => { if (r.url().includes('/prod-api/captchaImage')) { try { cap = await r.json() } catch (e) {} } })
  await page.goto('http://localhost:8088/', { waitUntil: 'domcontentloaded' })
  await page.waitForTimeout(2000)
  if (!cap) cap = await page.evaluate(async () => (await fetch('/prod-api/captchaImage')).json())
  const code = redisGet('captcha_codes:' + cap.uuid)
  await page.fill('input[placeholder="账号"]', 'admin')
  await page.fill('input[placeholder="密码"]', 'Admin@2025-')
  await page.fill('input[placeholder="验证码"]', code)
  await page.click('button:has-text("登 录")')
  await page.waitForURL('**/index', { timeout: 15000 })
  await page.waitForTimeout(1500)
  const cookies = await context.cookies()
  const tokenCookie = cookies.find(c => c.name === 'xmgl-zbgl-token')
  console.log('token cookie found:', !!tokenCookie)
  const urls = [
    'http://localhost:8088/prod-api/base/snapshotflow/list?pageNum=1&pageSize=10&applyTime1=2026-12-23%2000%3A00%3A00&applyTime2=2026-12-23%2013%3A50%3A56&type=2',
    'http://localhost:8088/prod-api/base/feerecords/list?pageNum=1&pageSize=10&applyTime1=2026-12-23%2000%3A00%3A00&applyTime2=2026-12-23%2013%3A50%3A56&type=2',
    'http://localhost:8088/prod-api/base/feerecords/list?pageNum=1&pageSize=10&inApplyTime1=2026-12-23%2000%3A00%3A00&inApplyTime2=2026-12-23%2013%3A50%3A56&type=2'
  ]
  for (const u of urls) {
    const r = await page.evaluate(async ({ u, token }) => {
      const resp = await fetch(u, { headers: { Authorization: 'Bearer ' + token } })
      const text = await resp.text()
      return { status: resp.status, len: text.length, body: text.slice(0, 500) }
    }, { u, token: tokenCookie ? tokenCookie.value : '' })
    console.log('URL:', u.replace('http://localhost:8088', ''))
    console.log(JSON.stringify(r))
  }
  await browser.close()
})().catch(e => { console.error(e); process.exit(1) })
