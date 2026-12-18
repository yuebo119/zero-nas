using System.Globalization;
using System.Text;
using Nexus.Core.DTOs;

namespace Nexus.Infrastructure.Updates;

/// <summary>
/// 升级步骤与升级脚本生成：按部署模式（docker/native）与操作系统生成对应命令。
/// 路径默认值来自 docs/07-部署运维文档.md（Docker Compose / /opt/nexus-nas / C:\NexusNAS），
/// 生成脚本支持通过参数或环境变量覆盖安装目录与服务名。
/// </summary>
internal static class UpdatePlanBuilder
{
    private const string LinuxInstallDir = "/opt/nexus-nas";
    private const string WindowsInstallDir = @"C:\NexusNAS";

    public static IReadOnlyList<UpdateUpgradeStepDto> BuildSteps(
        UpdateEnvironmentDto env,
        UpdateReleaseDto release,
        UpdateDownloadProgressDto download)
    {
        var packagePath = ResolvePackagePath(env, release, download);
        var sourceDir = JoinForOs(env.OperatingSystem, env.UpdateDirectory, release.Version, "source");

        if (env.DeploymentMode == "docker")
        {
            return
            [
                new UpdateUpgradeStepDto("backup", []),
                new UpdateUpgradeStepDto("dockerCompose",
                [
                    "docker compose pull",
                    "docker compose up -d",
                    "# 若使用本地源码构建：git pull && docker compose up -d --build"
                ]),
                new UpdateUpgradeStepDto("verify", ["curl -sf http://localhost:5000/health/live"])
            ];
        }

        if (env.OperatingSystem == "windows")
        {
            var dbPath = JoinForOs(env.OperatingSystem, env.DataDirectory, "nexus.db");
            var dbBackup = JoinForOs(env.OperatingSystem, env.DataDirectory, "nexus.db.bak");
            var apiDir = JoinForOs(env.OperatingSystem, WindowsInstallDir, "api");
            return
            [
                new UpdateUpgradeStepDto("backup",
                [
                    $"Copy-Item {PsQuote(dbPath)} {PsQuote(dbBackup)} -ErrorAction SilentlyContinue"
                ]),
                new UpdateUpgradeStepDto("extract",
                [
                    $"Expand-Archive -Path {PsQuote(packagePath)} -DestinationPath {PsQuote(sourceDir)} -Force",
                    $"Set-Location (Get-ChildItem {PsQuote(sourceDir)} -Directory | Select-Object -First 1)"
                ]),
                new UpdateUpgradeStepDto("build",
                [
                    $"dotnet publish backend\\src\\Nexus.API\\Nexus.API.csproj -c Release -r win-x64 --self-contained -o {PsQuote(apiDir)}",
                    "Push-Location frontend; npm ci; npm run build; Pop-Location"
                ]),
                new UpdateUpgradeStepDto("restart", ["Restart-Service NexusAPI"]),
                new UpdateUpgradeStepDto("verify", ["curl.exe -sf http://localhost:5000/health/live"])
            ];
        }

        var linuxDbPath = JoinForOs(env.OperatingSystem, env.DataDirectory, "nexus.db");
        var linuxDbBackup = JoinForOs(env.OperatingSystem, env.DataDirectory, "nexus.db.bak");
        var linuxApiDir = JoinForOs(env.OperatingSystem, LinuxInstallDir, "api");
        return
        [
            new UpdateUpgradeStepDto("backup",
            [
                $"cp {ShQuote(linuxDbPath)} {ShQuote(linuxDbBackup)}"
            ]),
            new UpdateUpgradeStepDto("extract",
            [
                $"mkdir -p {ShQuote(sourceDir)}",
                $"unzip -o {ShQuote(packagePath)} -d {ShQuote(sourceDir)}",
                $"cd {ShQuote(sourceDir)}/*"
            ]),
            new UpdateUpgradeStepDto("build",
            [
                $"dotnet publish backend/src/Nexus.API/Nexus.API.csproj -c Release -r linux-x64 --self-contained -o {ShQuote(linuxApiDir)}",
                "cd frontend && npm ci && npm run build"
            ]),
            new UpdateUpgradeStepDto("restart", ["sudo systemctl restart nexus-api nexus-web"]),
            new UpdateUpgradeStepDto("verify", ["curl -sf http://localhost:5000/health/live"])
        ];
    }

    public static (string FileName, string Content) BuildScript(
        UpdateEnvironmentDto env,
        UpdateReleaseDto release,
        UpdateDownloadProgressDto download)
    {
        var isWindows = env.OperatingSystem == "windows";
        var fileName = $"upgrade-zero-nas-{release.Version}.{(isWindows ? "ps1" : "sh")}";
        var content = isWindows
            ? BuildPowerShellScript(env, release, download)
            : BuildBashScript(env, release, download);
        return (fileName, content);
    }

    private static string BuildBashScript(
        UpdateEnvironmentDto env,
        UpdateReleaseDto release,
        UpdateDownloadProgressDto download)
    {
        var stamp = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss 'UTC'", CultureInfo.InvariantCulture);
        var sb = new StringBuilder();
        if (env.DeploymentMode == "docker")
        {
            sb.AppendLine("#!/usr/bin/env bash");
            sb.AppendLine("# Zero-NAS 升级脚本（Docker 部署）");
            sb.AppendLine($"# 目标版本: v{release.Version}");
            sb.AppendLine($"# 生成时间: {stamp}");
            sb.AppendLine("# 用法: 在宿主机 docker-compose.yml 所在目录执行:");
            sb.AppendLine($"#   bash upgrade-zero-nas-{release.Version}.sh [images|source]");
            sb.AppendLine("#   images: 使用 GHCR 发布镜像（docker compose pull && docker compose up -d）");
            sb.AppendLine("#   source: 使用本地源码构建（git pull && docker compose up -d --build）");
            sb.AppendLine("set -euo pipefail");
            sb.AppendLine();
            sb.AppendLine("MODE=\"${1:-images}\"");
            sb.AppendLine($"VERSION=\"{release.Version}\"");
            sb.AppendLine();
            sb.AppendLine("echo \"[1/3] 请确认已备份 nexus-data / nexus-storage 数据卷与 .env\"");
            sb.AppendLine("echo \"[2/3] 更新并重启服务 (mode=$MODE)...\"");
            sb.AppendLine("if [ \"$MODE\" = \"source\" ]; then");
            sb.AppendLine("  git pull");
            sb.AppendLine("  docker compose up -d --build");
            sb.AppendLine("else");
            sb.AppendLine("  docker compose pull");
            sb.AppendLine("  docker compose up -d");
            sb.AppendLine("fi");
            sb.AppendLine("echo \"[3/3] 验证服务健康状态...\"");
            sb.AppendLine("curl -sf http://localhost:5000/health/live");
            sb.AppendLine("echo");
            sb.AppendLine("echo \"升级完成，请刷新页面确认版本为 v$VERSION\"");
            return sb.ToString();
        }

        var packagePath = ResolvePackagePath(env, release, download);
        var sha256 = ResolveSha256(release, download);
        var dataDir = env.DataDirectory;
        sb.AppendLine("#!/usr/bin/env bash");
        sb.AppendLine("# Zero-NAS 升级脚本（Linux 原生部署）");
        sb.AppendLine($"# 目标版本: v{release.Version}");
        sb.AppendLine($"# 生成时间: {stamp}");
        sb.AppendLine($"# 默认目录遵循 docs/07-部署运维文档.md（{LinuxInstallDir}，systemd 服务 nexus-api / nexus-web）；");
        sb.AppendLine("# 如实际安装路径或服务名不同，请先调整下方环境变量前缀或脚本变量。");
        sb.AppendLine("# 需要 root 权限写入安装目录与重启服务（脚本会自动在需要处加 sudo）。");
        sb.AppendLine("set -euo pipefail");
        sb.AppendLine();
        sb.AppendLine($"VERSION=\"{release.Version}\"");
        sb.AppendLine($"INSTALL_DIR=\"${{NEXUS_INSTALL_DIR:-{LinuxInstallDir}}}\"");
        sb.AppendLine($"DATA_DIR=\"${{NEXUS_DATA_PATH:-{dataDir}}}\"");
        sb.AppendLine("API_SERVICE=\"${NEXUS_API_SERVICE:-nexus-api}\"");
        sb.AppendLine("WEB_SERVICE=\"${NEXUS_WEB_SERVICE:-nexus-web}\"");
        sb.AppendLine($"PACKAGE_PATH=\"${{1:-{packagePath}}}\"");
        sb.AppendLine($"EXPECTED_SHA256=\"{sha256}\"");
        sb.AppendLine("SUDO=\"\"");
        sb.AppendLine("if [ \"$(id -u)\" -ne 0 ]; then SUDO=\"sudo\"; fi");
        sb.AppendLine();
        sb.AppendLine("echo \"[1/6] 校验升级包...\"");
        sb.AppendLine("if [ ! -f \"$PACKAGE_PATH\" ]; then");
        sb.AppendLine("  echo \"升级包不存在: $PACKAGE_PATH\" >&2");
        sb.AppendLine("  exit 1");
        sb.AppendLine("fi");
        sb.AppendLine("if [ -n \"$EXPECTED_SHA256\" ]; then");
        sb.AppendLine("  echo \"$EXPECTED_SHA256  $PACKAGE_PATH\" | sha256sum -c -");
        sb.AppendLine("else");
        sb.AppendLine("  sha256sum \"$PACKAGE_PATH\"");
        sb.AppendLine("fi");
        sb.AppendLine();
        sb.AppendLine("echo \"[2/6] 备份数据库...\"");
        sb.AppendLine("if [ -f \"$DATA_DIR/nexus.db\" ]; then");
        sb.AppendLine("  $SUDO cp \"$DATA_DIR/nexus.db\" \"$DATA_DIR/nexus.db.bak-$(date +%Y%m%d%H%M%S)\"");
        sb.AppendLine("fi");
        sb.AppendLine();
        sb.AppendLine("echo \"[3/6] 解压升级包并构建...\"");
        sb.AppendLine("WORK_DIR=\"$(mktemp -d)\"");
        sb.AppendLine("trap 'rm -rf \"$WORK_DIR\"' EXIT");
        sb.AppendLine("unzip -q \"$PACKAGE_PATH\" -d \"$WORK_DIR\"");
        sb.AppendLine("SRC_DIR=\"\"");
        sb.AppendLine("for dir in \"$WORK_DIR\"/*/; do SRC_DIR=\"${dir%/}\"; break; done");
        sb.AppendLine("if [ -z \"$SRC_DIR\" ]; then echo \"升级包解压失败\" >&2; exit 1; fi");
        sb.AppendLine("dotnet publish \"$SRC_DIR/backend/src/Nexus.API/Nexus.API.csproj\" -c Release -r linux-x64 --self-contained -o \"$WORK_DIR/api\"");
        sb.AppendLine("(cd \"$SRC_DIR/frontend\" && npm ci && npm run build)");
        sb.AppendLine();
        sb.AppendLine("echo \"[4/6] 停止服务并安装后端...\"");
        sb.AppendLine("$SUDO systemctl stop \"$API_SERVICE\" \"$WEB_SERVICE\" || true");
        sb.AppendLine("$SUDO mkdir -p \"$INSTALL_DIR/api\"");
        sb.AppendLine("$SUDO cp -r \"$WORK_DIR/api/.\" \"$INSTALL_DIR/api/\"");
        sb.AppendLine();
        sb.AppendLine("echo \"[5/6] 安装前端...\"");
        sb.AppendLine("$SUDO mkdir -p \"$INSTALL_DIR/web/.next/static\" \"$INSTALL_DIR/web/public\"");
        sb.AppendLine("$SUDO cp -r \"$SRC_DIR/frontend/.next/standalone/.\" \"$INSTALL_DIR/web/\"");
        sb.AppendLine("$SUDO cp -r \"$SRC_DIR/frontend/.next/static/.\" \"$INSTALL_DIR/web/.next/static/\"");
        sb.AppendLine("$SUDO cp -r \"$SRC_DIR/frontend/public/.\" \"$INSTALL_DIR/web/public/\"");
        sb.AppendLine();
        sb.AppendLine("echo \"[6/6] 重启服务并验证...\"");
        sb.AppendLine("$SUDO systemctl start \"$API_SERVICE\" \"$WEB_SERVICE\"");
        sb.AppendLine("sleep 3");
        sb.AppendLine("curl -sf http://localhost:5000/health/live");
        sb.AppendLine("echo");
        sb.AppendLine("echo \"升级完成，请刷新页面确认版本为 v$VERSION\"");
        return sb.ToString();
    }

    private static string BuildPowerShellScript(
        UpdateEnvironmentDto env,
        UpdateReleaseDto release,
        UpdateDownloadProgressDto download)
    {
        var stamp = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss 'UTC'", CultureInfo.InvariantCulture);
        var sb = new StringBuilder();
        if (env.DeploymentMode == "docker")
        {
            sb.AppendLine("param([ValidateSet('images', 'source')][string]$Mode = 'images')");
            sb.AppendLine("# Zero-NAS 升级脚本（Docker 部署）");
            sb.AppendLine($"# 目标版本: v{release.Version}");
            sb.AppendLine($"# 生成时间: {stamp}");
            sb.AppendLine("# 用法: 在宿主机 docker-compose.yml 所在目录执行:");
            sb.AppendLine($"#   powershell -ExecutionPolicy Bypass -File .\\upgrade-zero-nas-{release.Version}.ps1 [-Mode images|source]");
            sb.AppendLine("#   images: 使用 GHCR 发布镜像（docker compose pull && docker compose up -d）");
            sb.AppendLine("#   source: 使用本地源码构建（git pull && docker compose up -d --build）");
            sb.AppendLine("$ErrorActionPreference = 'Stop'");
            sb.AppendLine($"$Version = '{release.Version}'");
            sb.AppendLine();
            sb.AppendLine("Write-Host '[1/3] 请确认已备份 nexus-data / nexus-storage 数据卷与 .env'");
            sb.AppendLine("Write-Host \"[2/3] 更新并重启服务 (Mode=$Mode)...\"");
            sb.AppendLine("if ($Mode -eq 'source') {");
            sb.AppendLine("  git pull");
            sb.AppendLine("  if ($LASTEXITCODE -ne 0) { throw 'git pull 失败' }");
            sb.AppendLine("  docker compose up -d --build");
            sb.AppendLine("} else {");
            sb.AppendLine("  docker compose pull");
            sb.AppendLine("  docker compose up -d");
            sb.AppendLine("}");
            sb.AppendLine("Write-Host '[3/3] 验证服务健康状态...'");
            sb.AppendLine("curl.exe -sf http://localhost:5000/health/live");
            sb.AppendLine("if ($LASTEXITCODE -ne 0) { throw '健康检查失败，请检查 docker compose logs' }");
            sb.AppendLine("Write-Host \"升级完成，请刷新页面确认版本为 v$Version\"");
            return sb.ToString();
        }

        var packagePath = ResolvePackagePath(env, release, download);
        var sha256 = ResolveSha256(release, download);
        sb.AppendLine("param(");
        sb.AppendLine($"  [string]$InstallDir = {PsQuote(WindowsInstallDir)},");
        sb.AppendLine($"  [string]$PackagePath = {PsQuote(packagePath)},");
        sb.AppendLine($"  [string]$DataDir = {PsQuote(env.DataDirectory)},");
        sb.AppendLine("  [string]$ServiceName = 'NexusAPI',");
        sb.AppendLine("  [string]$WebServiceName = ''");
        sb.AppendLine(")");
        sb.AppendLine("# Zero-NAS 升级脚本（Windows 原生部署）");
        sb.AppendLine($"# 目标版本: v{release.Version}");
        sb.AppendLine($"# 生成时间: {stamp}");
        sb.AppendLine($"# 默认目录遵循 docs/07-部署运维文档.md（{WindowsInstallDir}，服务名 NexusAPI）；");
        sb.AppendLine("# 如实际安装路径、服务名或前端服务不同，请通过参数覆盖（-InstallDir / -ServiceName / -WebServiceName）。");
        sb.AppendLine("$ErrorActionPreference = 'Stop'");
        sb.AppendLine($"$Version = '{release.Version}'");
        sb.AppendLine($"$ExpectedSha256 = '{sha256}'");
        sb.AppendLine();
        sb.AppendLine("Write-Host '[1/6] 校验升级包...'");
        sb.AppendLine("if (-not (Test-Path -LiteralPath $PackagePath)) { throw \"升级包不存在: $PackagePath\" }");
        sb.AppendLine("$hash = (Get-FileHash -LiteralPath $PackagePath -Algorithm SHA256).Hash.ToLowerInvariant()");
        sb.AppendLine("if ($ExpectedSha256 -and $hash -ne $ExpectedSha256) { throw \"SHA-256 校验失败: $hash\" }");
        sb.AppendLine();
        sb.AppendLine("Write-Host '[2/6] 备份数据库...'");
        sb.AppendLine("$dbFile = Join-Path $DataDir 'nexus.db'");
        sb.AppendLine("if (Test-Path -LiteralPath $dbFile) {");
        sb.AppendLine("  Copy-Item -LiteralPath $dbFile -Destination \"$dbFile.bak-$(Get-Date -Format yyyyMMddHHmmss)\"");
        sb.AppendLine("}");
        sb.AppendLine();
        sb.AppendLine("$WorkDir = Join-Path $env:TEMP ('zero-nas-upgrade-' + [guid]::NewGuid().ToString('N'))");
        sb.AppendLine("try {");
        sb.AppendLine("  Write-Host '[3/6] 解压升级包...'");
        sb.AppendLine("  Expand-Archive -LiteralPath $PackagePath -DestinationPath $WorkDir -Force");
        sb.AppendLine("  $SrcDir = Get-ChildItem -LiteralPath $WorkDir -Directory | Select-Object -First 1");
        sb.AppendLine("  if (-not $SrcDir) { throw '升级包解压失败' }");
        sb.AppendLine();
        sb.AppendLine("  Write-Host '[4/6] 停止服务并构建发布后端...'");
        sb.AppendLine("  Stop-Service -Name $ServiceName -ErrorAction SilentlyContinue");
        sb.AppendLine("  if ($WebServiceName) { Stop-Service -Name $WebServiceName -ErrorAction SilentlyContinue }");
        sb.AppendLine("  $ApiDir = Join-Path $InstallDir 'api'");
        sb.AppendLine("  dotnet publish (Join-Path $SrcDir.FullName 'backend\\src\\Nexus.API\\Nexus.API.csproj') -c Release -r win-x64 --self-contained -o $ApiDir");
        sb.AppendLine("  if ($LASTEXITCODE -ne 0) { throw '后端发布失败' }");
        sb.AppendLine();
        sb.AppendLine("  Write-Host '[5/6] 构建并安装前端...'");
        sb.AppendLine("  $WebDir = Join-Path $InstallDir 'web'");
        sb.AppendLine("  Push-Location (Join-Path $SrcDir.FullName 'frontend')");
        sb.AppendLine("  npm ci");
        sb.AppendLine("  if ($LASTEXITCODE -ne 0) { Pop-Location; throw 'npm ci 失败' }");
        sb.AppendLine("  npm run build");
        sb.AppendLine("  if ($LASTEXITCODE -ne 0) { Pop-Location; throw '前端构建失败' }");
        sb.AppendLine("  New-Item -ItemType Directory -Force -Path (Join-Path $WebDir '.next\\static'), (Join-Path $WebDir 'public') | Out-Null");
        sb.AppendLine("  Copy-Item -Path '.next\\standalone\\*' -Destination $WebDir -Recurse -Force");
        sb.AppendLine("  Copy-Item -Path '.next\\static\\*' -Destination (Join-Path $WebDir '.next\\static') -Recurse -Force");
        sb.AppendLine("  Copy-Item -Path 'public\\*' -Destination (Join-Path $WebDir 'public') -Recurse -Force");
        sb.AppendLine("  Pop-Location");
        sb.AppendLine();
        sb.AppendLine("  Write-Host '[6/6] 启动服务并验证...'");
        sb.AppendLine("  Start-Service -Name $ServiceName");
        sb.AppendLine("  if ($WebServiceName) { Start-Service -Name $WebServiceName }");
        sb.AppendLine("  Start-Sleep -Seconds 3");
        sb.AppendLine("  Invoke-WebRequest -Uri 'http://localhost:5000/health/live' -UseBasicParsing | Out-Null");
        sb.AppendLine("  Write-Host \"升级完成，请刷新页面确认版本为 v$Version\"");
        sb.AppendLine("} finally {");
        sb.AppendLine("  if (Test-Path -LiteralPath $WorkDir) { Remove-Item -LiteralPath $WorkDir -Recurse -Force -ErrorAction SilentlyContinue }");
        sb.AppendLine("}");
        return sb.ToString();
    }

    internal static string ResolvePackagePath(
        UpdateEnvironmentDto env,
        UpdateReleaseDto release,
        UpdateDownloadProgressDto download)
    {
        if (download.State == "completed"
            && !string.IsNullOrWhiteSpace(download.SavedPath)
            && string.Equals(download.Version, release.Version, StringComparison.OrdinalIgnoreCase))
        {
            return download.SavedPath;
        }

        var fileName = string.IsNullOrWhiteSpace(release.PackageName)
            ? $"zero-nas-{release.Version}.zip"
            : release.PackageName;
        return JoinForOs(env.OperatingSystem, env.UpdateDirectory, release.Version, fileName);
    }

    private static string ResolveSha256(UpdateReleaseDto release, UpdateDownloadProgressDto download)
        => download.State == "completed"
           && !string.IsNullOrWhiteSpace(download.Sha256)
           && string.Equals(download.Version, release.Version, StringComparison.OrdinalIgnoreCase)
            ? download.Sha256
            : string.Empty;

    private static string JoinForOs(string os, string root, params string[] segments)
    {
        var separator = os == "windows" ? "\\" : "/";
        var trimmed = root.TrimEnd('/', '\\');
        return segments.Length == 0 ? trimmed : trimmed + separator + string.Join(separator, segments);
    }

    private static string PsQuote(string value) => "'" + value.Replace("'", "''", StringComparison.Ordinal) + "'";

    private static string ShQuote(string value) => "'" + value.Replace("'", "'\\''", StringComparison.Ordinal) + "'";
}
