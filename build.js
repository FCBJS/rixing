// 日省 · Windows 原生版构建脚本
// 用法：
//   node build.js           完整构建（应用 Rixing.exe + 卸载程序 + 图形安装包 + 校验和）
//   node build.js app       只编译应用（开发时快速验证）
// 依赖：Windows 自带的 .NET Framework 4.x 编译器（csc.exe）与 Node.js；不需要联网，不需要 npm install。
const fs = require('fs');
const path = require('path');
const crypto = require('crypto');
const { execFileSync } = require('child_process');

const ROOT = __dirname;
const SRC = path.join(ROOT, 'src');
const APP_SRC = path.join(SRC, 'app');
const SETUP_SRC = path.join(SRC, 'setup');
const UNINST_SRC = path.join(SRC, 'uninstall');
const ASSETS = path.join(ROOT, 'assets');
const BUILD = path.join(ROOT, 'build');
const RELEASE = path.join(ROOT, 'release');
const CSC = process.env.CSC || 'C:\\Windows\\Microsoft.NET\\Framework64\\v4.0.30319\\csc.exe';
const MODE = (process.argv[2] || 'all').toLowerCase();

function fail(msg) { console.error('构建失败：' + msg); process.exit(1); }
if (!fs.existsSync(CSC)) fail('找不到 csc.exe：' + CSC + '（需要 Windows 自带的 .NET Framework 4.x）');

// ---- 1. 版本号 ----
const logicCs = fs.readFileSync(path.join(APP_SRC, 'Logic.cs'), 'utf8');
const vm = logicCs.match(/Version\s*=\s*"v([^"]+)"/);
if (!vm) fail('src/app/Logic.cs 里找不到 Version');
const version = vm[1];                 // 2.0.0
const versionTag = 'v' + version;
console.log('日省 Windows 原生版 ' + versionTag);

fs.mkdirSync(RELEASE, { recursive: true });
fs.mkdirSync(BUILD, { recursive: true });

function listCs(dir) {
  return fs.readdirSync(dir).filter(f => f.endsWith('.cs')).sort().map(f => path.join(dir, f));
}

function compile(args, label) {
  console.log('编译 ' + label + ' …');
  try {
    const out = execFileSync(CSC, args, { encoding: 'utf8', stdio: ['ignore', 'pipe', 'pipe'] });
    if (out && out.trim()) console.log(out.trim());
  } catch (e) {
    console.error((e.stdout || '') + '\n' + (e.stderr || '') + '\n' + (e.message || ''));
    fail(label + ' 编译失败');
  }
}

const BASE_REFS = [
  '/r:System.dll', '/r:System.Core.dll', '/r:System.Drawing.dll',
  '/r:System.Windows.Forms.dll', '/r:System.Web.Extensions.dll'
];

// ---- 2. 应用：release/Rixing.exe（单文件，无外部依赖）----
const appExe = path.join(RELEASE, 'Rixing.exe');
compile([
  '/nologo', '/noconfig', '/target:winexe', '/optimize+', '/codepage:65001', '/warn:4',
  '/out:' + appExe,
  '/win32icon:' + path.join(ASSETS, 'rixing.ico'),
  '/win32manifest:' + path.join(APP_SRC, 'app.manifest'),
  '/resource:' + path.join(ASSETS, 'rixing.ico') + ',app.ico',
  ...BASE_REFS,
  ...listCs(APP_SRC)
], 'Rixing.exe');

if (MODE === 'app') {
  console.log('产物：' + appExe + '（' + fs.statSync(appExe).size + ' 字节）');
  process.exit(0);
}

// ---- 3. 卸载程序：build/Uninstall.exe ----
const uninstallExe = path.join(BUILD, 'Uninstall.exe');
compile([
  '/nologo', '/noconfig', '/target:winexe', '/optimize+', '/codepage:65001',
  '/out:' + uninstallExe,
  '/win32icon:' + path.join(ASSETS, 'rixing.ico'),
  '/win32manifest:' + path.join(SRC, 'setup', 'setup.manifest'),
  '/resource:' + path.join(ASSETS, 'rixing.ico') + ',app.ico',
  ...BASE_REFS,
  ...listCs(UNINST_SRC)
], 'Uninstall.exe');

// ---- 4. 安装程序：release/Rixing-Setup-<版本>.exe ----
// 安装包里内嵌：应用 Rixing.exe、卸载程序 Uninstall.exe、图标（同时作为安装向导的界面图标）
const setupCsGen = path.join(BUILD, 'Setup.gen.cs');
const setupSrc = fs.readFileSync(path.join(SETUP_SRC, 'Setup.cs'), 'utf8')
  .replace(/@@VERSION@@/g, version)
  .replace(/@@APP_EXE_SIZE@@/g, String(fs.statSync(appExe).size));
fs.writeFileSync(setupCsGen, setupSrc, 'utf8');

const setupExe = path.join(RELEASE, 'Rixing-Setup-' + version + '.exe');
compile([
  '/nologo', '/noconfig', '/target:winexe', '/optimize+', '/codepage:65001',
  '/out:' + setupExe,
  '/win32icon:' + path.join(ASSETS, 'rixing.ico'),
  '/win32manifest:' + path.join(SRC, 'setup', 'setup.manifest'),
  '/resource:' + appExe + ',payload.Rixing.exe',
  '/resource:' + uninstallExe + ',payload.Uninstall.exe',
  '/resource:' + path.join(ASSETS, 'rixing.ico') + ',app.ico',
  ...BASE_REFS,
  setupCsGen
], 'Setup');

// ---- 5. 校验和 ----
function sha256(file) {
  return crypto.createHash('sha256').update(fs.readFileSync(file)).digest('hex');
}
const lines = [];
lines.push(sha256(setupExe) + '  Rixing-Setup-' + version + '.exe');
lines.push(sha256(appExe) + '  Rixing.exe');
fs.writeFileSync(path.join(RELEASE, 'SHA256SUMS.txt'), lines.join('\r\n') + '\r\n', 'ascii');

console.log('');
console.log('产物：');
for (const f of ['Rixing.exe', 'Rixing-Setup-' + version + '.exe']) {
  const p = path.join(RELEASE, f);
  console.log('  ' + f + '  ' + fs.statSync(p).size + ' 字节');
}
console.log('SHA-256：');
for (const l of lines) console.log('  ' + l);
