#!/usr/bin/env node
/**
 * 单文件 exe 构建脚本（路线 B：前端静态导出 + 后端内嵌托管）：
 * 1. frontend 执行 npm run build:static → out/（纯静态 HTML/CSS/JS）
 * 2. dotnet publish 后端自包含单文件（内嵌 out/ 与默认 appsettings.json）
 * 3. 复制唯一产物到 dist/zero-nas-{version}-{rid}.exe 并生成 .sha256
 *
 * 用法: node scripts/build-single-exe.mjs [win-x64|linux-x64]
 */
import { execFileSync } from 'node:child_process';
import crypto from 'node:crypto';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const rid = process.argv[2] || 'win-x64';
const version = fs.readFileSync(path.join(root, 'VERSION'), 'utf8').trim();
const frontendDir = path.join(root, 'frontend');
const staticOut = path.join(frontendDir, 'out');
const distDir = path.join(root, 'dist');
const publishDir = path.join(distDir, 'single-exe', rid);

const isWindowsHost = process.platform === 'win32';

function run(command, args, cwd = root) {
  console.log(`\n> ${command} ${args.join(' ')}`);
  execFileSync(command, args, { cwd, stdio: 'inherit', env: process.env });
}

// Windows 上 Node 24 不允许直接 spawn npm.cmd（EINVAL），经 cmd.exe /c 调用
function runNpm(args, cwd) {
  if (!isWindowsHost) {
    run('npm', args, cwd);
    return;
  }
  const commandLine = ['npm', ...args.map((arg) => (/\s/.test(arg) ? `"${arg}"` : arg))].join(' ');
  run(process.env.ComSpec || 'cmd.exe', ['/d', '/s', '/c', commandLine], cwd);
}

// 1. 前端依赖与静态导出
if (!fs.existsSync(path.join(frontendDir, 'node_modules'))) {
  runNpm(['ci'], frontendDir);
}
runNpm(['run', 'build:static'], frontendDir);
if (!fs.existsSync(path.join(staticOut, 'zh-CN', 'index.html'))) {
  throw new Error(`前端静态导出产物缺失: ${path.join(staticOut, 'zh-CN', 'index.html')}`);
}

// 2. 后端自包含单文件发布（内嵌前端 out/ 与默认 appsettings.json）
fs.rmSync(publishDir, { recursive: true, force: true });
run('dotnet', [
  'publish',
  path.join('backend', 'src', 'Nexus.API', 'Nexus.API.csproj'),
  '-c', 'Release',
  '-r', rid,
  '--self-contained', 'true',
  '-p:PublishSingleFile=true',
  '-p:IncludeNativeLibrariesForSelfExtract=true',
  '-p:EmbedFrontend=true',
  `-p:FrontendOutDir=${staticOut}`,
  '-p:DebugType=None',
  '-p:DebugSymbols=false',
  '-o', publishDir,
]);

// 3. 只保留单个可执行产物 + SHA-256
const executableName = rid.startsWith('win') ? 'Nexus.API.exe' : 'Nexus.API';
const published = path.join(publishDir, executableName);
if (!fs.existsSync(published)) {
  throw new Error(`发布产物缺失: ${published}`);
}

const extension = executableName.endsWith('.exe') ? '.exe' : '';
const artifactName = `zero-nas-${version}-${rid}${extension}`;
const artifactPath = path.join(distDir, artifactName);
fs.mkdirSync(distDir, { recursive: true });
fs.copyFileSync(published, artifactPath);

const sha256 = crypto.createHash('sha256').update(fs.readFileSync(artifactPath)).digest('hex');
fs.writeFileSync(`${artifactPath}.sha256`, `${sha256}  ${artifactName}\n`, 'utf8');

const sizeMb = (fs.statSync(artifactPath).size / 1024 / 1024).toFixed(1);
console.log(`\n单文件产物: ${artifactPath} (${sizeMb} MB)`);
console.log(`SHA-256: ${sha256}`);
