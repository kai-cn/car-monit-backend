/**
 * @description front-new WSL 生产部署端到端验证：经 HA VIP/Windows 入口登录（admin 用户），
 *              在“系统管理 > 参数设置”页面完成 UI 新增/查询/修改/删除（CRUD），并断言全过程
 *              无 console error、无页面异常、无 HTTP 4xx/5xx、无业务 code!=200。
 * @author Tencent Hunyuan Hy
 * @date 2026-12-22 11:30:00
 * @usage node crud-e2e.js
 * @dependencies playwright-core、本机 Chrome、WSL redis-single（读取验证码答案）
 */
'use strict'
const { chromium } = require('playwright-core')
const { execFileSync } = require('child_process')
const fs = require('fs')
const path = require('path')

const WSL = 'openEuler-24.03-LTS-SP4'
const BASE = process.env.BASE_URL || 'http://localhost:8088'
const USER = process.env.E2E_USER || 'admin'
const PASS = process.env.E2E_PASS || 'Admin@2025-'
const OUT = path.join(__dirname, 'artifacts')
fs.mkdirSync(OUT, { recursive: true })

function redisGet(key) {
  const out = execFileSync('wsl.exe', ['-d', WSL, '--', 'docker', 'exec', 'redis-single', 'redis-cli', 'get', key], { encoding: 'utf8' })
  const raw = out.trim()
  try {
    const parsed = JSON.parse(raw)
    return typeof parsed === 'string' ? parsed : String(parsed)
  } catch (e) {
    return raw.replace(/^"|"$/g, '')
  }
}

function assertNoErrors(state, step) {
  const problems = []
  if (state.pageErrors.length) problems.push('pageErrors=' + JSON.stringify(state.pageErrors))
  if (state.consoleErrors.length) problems.push('consoleErrors=' + JSON.stringify(state.consoleErrors))
  if (state.requestFailed.length) problems.push('requestFailed=' + JSON.stringify(state.requestFailed))
  if (state.httpErrors.length) problems.push('httpErrors=' + JSON.stringify(state.httpErrors))
  if (state.apiNon200.length) problems.push('apiNon200=' + JSON.stringify(state.apiNon200))
  if (problems.length) {
    throw new Error(`页面报错[${step}]: ` + problems.join(' | '))
  }
}

;(async () => {
  const browser = await chromium.launch({
    executablePath: 'C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe',
    headless: true
  })
  const context = await browser.newContext({ viewport: { width: 1600, height: 900 } })
  const page = await context.newPage()

  const state = { consoleErrors: [], pageErrors: [], requestFailed: [], httpErrors: [], apiNon200: [] }
  page.on('console', m => { if (m.type() === 'error') state.consoleErrors.push(m.text().slice(0, 300)) })
  page.on('pageerror', e => state.pageErrors.push(String(e && e.stack || e).slice(0, 500)))
  page.on('requestfailed', r => state.requestFailed.push({ url: r.url(), err: r.failure() && r.failure().errorText }))
  page.on('response', async r => {
    if (r.status() >= 400) state.httpErrors.push({ status: r.status(), url: r.url() })
    if (r.url().includes('/prod-api/')) {
      try {
        const ct = r.headers()['content-type'] || ''
        if (ct.includes('application/json')) {
          const j = await r.json()
          if (j && j.code !== undefined && Number(j.code) !== 200) {
            state.apiNon200.push({ url: r.url(), status: r.status(), code: j.code, msg: j.msg })
          }
        }
      } catch (e) { /* ignore */ }
    }
  })

  let captchaResp = null
  page.on('response', async r => {
    if (r.url().includes('/prod-api/captchaImage')) {
      try { captchaResp = await r.json() } catch (e) {}
    }
  })

  // ---------- 登录 ----------
  await page.goto(BASE + '/', { waitUntil: 'domcontentloaded', timeout: 30000 })
  await page.waitForTimeout(2000)
  if (!captchaResp) {
    captchaResp = await page.evaluate(async () => (await fetch('/prod-api/captchaImage')).json())
  }
  const code = redisGet('captcha_codes:' + captchaResp.uuid)
  await page.fill('input[placeholder="账号"]', USER)
  await page.fill('input[placeholder="密码"]', PASS)
  await page.fill('input[placeholder="验证码"]', code)
  await page.click('button:has-text("登 录")')
  await page.waitForURL('**/index', { timeout: 15000 })
  await page.waitForTimeout(2500)
  console.log('[OK] 登录成功，进入首页:', page.url())
  await page.screenshot({ path: path.join(OUT, '10-home.png'), fullPage: true })
  assertNoErrors(state, '登录/首页')

  // ---------- 进入 系统管理 > 参数设置 ----------
  await page.locator('.el-submenu__title', { hasText: '系统管理' }).first().click()
  await page.waitForTimeout(600)
  await page.locator('.el-menu-item', { hasText: '参数设置' }).first().click()
  await page.waitForURL('**/system/config', { timeout: 10000 })
  await page.waitForTimeout(1500)
  console.log('[OK] 进入参数设置页面:', page.url())
  await page.screenshot({ path: path.join(OUT, '11-config-list.png'), fullPage: true })
  assertNoErrors(state, '参数设置列表')

  const key = 'wsl_e2e_' + Date.now()
  const name = 'WSL端到端测试参数'
  const val1 = 'v1'
  const val2 = 'v2_updated'

  // ---------- Create：新增 ----------
  await page.locator('button', { hasText: '新增' }).first().click()
  const dialog = page.locator('.el-dialog__wrapper:visible .el-dialog')
  await dialog.waitFor({ state: 'visible', timeout: 5000 })
  await dialog.locator('input[placeholder="请输入参数名称"]').fill(name)
  await dialog.locator('input[placeholder="请输入参数键名"]').fill(key)
  await dialog.locator('input[placeholder="请输入参数键值"]').fill(val1)
  // NOTE: 默认单选项为“系统内置=是(Y)”，后端禁止删除内置参数；测试记录需选“否(N)”以便完成删除闭环
  await dialog.locator('.el-radio', { hasText: '否' }).first().click()
  await dialog.locator('button', { hasText: '确 定' }).click()
  await page.locator('.el-message--success', { hasText: '新增成功' }).waitFor({ timeout: 8000 })
  console.log('[OK] Create 新增成功 key=', key)
  assertNoErrors(state, '新增参数')

  // ---------- Read：按参数键名查询并断言新记录 ----------
  const queryKeyInput = page.locator('form:has(button:has-text("搜索")) input[placeholder="请输入参数键名"]')
  await queryKeyInput.fill(key)
  await page.locator('button', { hasText: '搜索' }).first().click()
  await page.waitForTimeout(1200)
  const rowCreate = page.locator('.el-table__body-wrapper tbody tr', { hasText: key })
  await rowCreate.first().waitFor({ timeout: 8000 })
  const rowTextCreate = (await rowCreate.first().innerText()).replace(/\s+/g, ' ')
  if (!rowTextCreate.includes(val1)) throw new Error('查询结果未包含新增值: ' + rowTextCreate)
  console.log('[OK] Read 查询命中:', rowTextCreate)
  await page.screenshot({ path: path.join(OUT, '12-config-created.png'), fullPage: true })
  assertNoErrors(state, '查询参数')

  // ---------- Update：修改参数值 ----------
  await rowCreate.first().locator('button', { hasText: '修改' }).click()
  const editDialog = page.locator('.el-dialog__wrapper:visible .el-dialog')
  await editDialog.waitFor({ state: 'visible', timeout: 5000 })
  await editDialog.locator('input[placeholder="请输入参数键值"]').fill(val2)
  await editDialog.locator('button', { hasText: '确 定' }).click()
  await page.locator('.el-message--success', { hasText: '修改成功' }).waitFor({ timeout: 8000 })
  await page.waitForTimeout(1000)
  const rowAfterEdit = page.locator('.el-table__body-wrapper tbody tr', { hasText: key })
  const rowTextEdit = (await rowAfterEdit.first().innerText()).replace(/\s+/g, ' ')
  if (!rowTextEdit.includes(val2)) throw new Error('修改后列表未更新为 ' + val2 + ': ' + rowTextEdit)
  console.log('[OK] Update 修改成功:', rowTextEdit)
  await page.screenshot({ path: path.join(OUT, '13-config-updated.png'), fullPage: true })
  assertNoErrors(state, '修改参数')

  // ---------- Delete：删除测试记录 ----------
  await rowAfterEdit.first().locator('button', { hasText: '删除' }).click()
  const msgBox = page.locator('.el-message-box')
  await msgBox.waitFor({ state: 'visible', timeout: 5000 })
  await msgBox.locator('button', { hasText: '确定' }).click()
  await page.locator('.el-message--success', { hasText: '删除成功' }).waitFor({ timeout: 8000 })
  await page.waitForTimeout(1200)
  const rowAfterDelete = page.locator('.el-table__body-wrapper tbody tr', { hasText: key })
  if (await rowAfterDelete.count() !== 0) throw new Error('删除后列表仍存在测试记录')
  console.log('[OK] Delete 删除成功，列表已无测试记录')
  await page.screenshot({ path: path.join(OUT, '14-config-deleted.png'), fullPage: true })
  assertNoErrors(state, '删除参数')

  // ---------- 首页/其他核心页面无报错快速巡检 ----------
  await page.goto(BASE + '/index', { waitUntil: 'domcontentloaded' })
  await page.waitForTimeout(2000)
  assertNoErrors(state, '返回首页')

  const summary = { ok: true, url: page.url(), key, steps: ['login', 'create', 'read', 'update', 'delete'], errors: state }
  fs.writeFileSync(path.join(OUT, 'crud-e2e-result.json'), JSON.stringify(summary, null, 2))
  console.log('PASS: 登录 + 参数设置页面 CRUD 全流程无页面报错')
  await browser.close()
})().catch(e => {
  console.error('E2E FAILED:', e && e.stack || e)
  process.exit(1)
})
