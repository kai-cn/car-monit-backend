/**
 * @description 探针：通过 HA VIP 入口登录 front-new，输出控制台/网络异常并截图，用于后续 CRUD 验证定位。
 * @author Tencent Hunyuan Hy
 * @date 2026-12-22 11:20:00
 * @usage node login-probe.js
 */
'use strict'
const { chromium } = require('playwright-core')
const { execFileSync } = require('child_process')
const fs = require('fs')
const path = require('path')

const WSL = 'openEuler-24.03-LTS-SP4'
const BASE = process.env.BASE_URL || 'http://localhost:8088'
const OUT = path.join(__dirname, 'artifacts')
fs.mkdirSync(OUT, { recursive: true })

function redisGet(key) {
  const out = execFileSync('wsl.exe', ['-d', WSL, '--', 'docker', 'exec', 'redis-single', 'redis-cli', 'get', key], { encoding: 'utf8' })
  const raw = out.trim()
  // NOTE: 后端验证码通过 JSON 序列化写入 Redis，取值形如 "\"0\""，需还原为真实答案
  try {
    const parsed = JSON.parse(raw)
    return typeof parsed === 'string' ? parsed : String(parsed)
  } catch (e) {
    return raw.replace(/^"|"$/g, '')
  }
}

;(async () => {
  const browser = await chromium.launch({
    executablePath: 'C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe',
    headless: true
  })
  const context = await browser.newContext({ viewport: { width: 1600, height: 900 } })
  const page = await context.newPage()
  const consoleLogs = []
  const pageErrors = []
  const failed = []
  const apiNon200 = []
  page.on('console', m => {
    if (['error', 'warning'].includes(m.type())) consoleLogs.push({ type: m.type(), text: m.text().slice(0, 300) })
  })
  page.on('pageerror', e => pageErrors.push(String(e && e.stack || e).slice(0, 500)))
  page.on('requestfailed', r => failed.push({ url: r.url(), err: r.failure() && r.failure().errorText }))
  page.on('response', async r => {
    const u = r.url()
    if (r.status() >= 400) consoleLogs.push({ type: 'http-' + r.status(), text: u })
    if (u.includes('/prod-api/')) {
      try {
        const ct = r.headers()['content-type'] || ''
        if (ct.includes('application/json')) {
          const j = await r.json()
          if (j && j.code !== undefined && Number(j.code) !== 200) {
            apiNon200.push({ url: u, status: r.status(), code: j.code, msg: j.msg })
          }
        }
      } catch (e) { /* ignore non-json */ }
    }
  })

  let captchaResp = null
  page.on('response', async r => {
    if (r.url().includes('/prod-api/captchaImage')) {
      try { captchaResp = await r.json() } catch (e) {}
    }
  })

  await page.goto(BASE + '/', { waitUntil: 'domcontentloaded', timeout: 30000 })
  await page.waitForTimeout(2500)
  console.log('URL after goto:', page.url())
  await page.screenshot({ path: path.join(OUT, '01-login.png'), fullPage: true })

  if (!captchaResp) {
    console.log('captchaResp not captured, fetch manually')
    const resp = await page.evaluate(async () => (await fetch('/prod-api/captchaImage')).json())
    captchaResp = resp
  }
  const uuid = captchaResp.uuid
  const code = redisGet('captcha_codes:' + uuid)
  console.log('captcha uuid=', uuid, 'code=', JSON.stringify(code))

  await page.fill('input[placeholder="账号"]', 'admin')
  await page.fill('input[placeholder="密码"]', 'Admin@2025-')
  await page.fill('input[placeholder="验证码"]', code)
  await page.click('button:has-text("登 录")')
  await page.waitForTimeout(6000)
  console.log('URL after login:', page.url())
  await page.screenshot({ path: path.join(OUT, '02-after-login.png'), fullPage: true })

  const menus = await page.$$eval('.el-submenu__title, .el-menu-item', els => els.map(e => (e.innerText || '').trim()).filter(Boolean))
  console.log('menus:', JSON.stringify(menus, null, 2).slice(0, 3000))
  console.log('consoleLogs:', JSON.stringify(consoleLogs, null, 2))
  console.log('pageErrors:', JSON.stringify(pageErrors, null, 2))
  console.log('failed:', JSON.stringify(failed, null, 2))
  console.log('apiNon200:', JSON.stringify(apiNon200, null, 2))

  fs.writeFileSync(path.join(OUT, 'login-probe-result.json'), JSON.stringify({ uuid, code, consoleLogs, pageErrors, failed, apiNon200, menus }, null, 2))
  await browser.close()
})().catch(e => { console.error('PROBE FAILED', e); process.exit(1) })
