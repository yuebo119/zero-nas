# Windows 安装 Docker 方法

## 用户问题

Windows 怎么安装 Docker 更简单？

## 回答

在 Windows 上安装 Docker，最简单的方式有两种：

### 方案一：Docker Desktop（推荐新手）

1. 下载 [Docker Desktop for Windows](https://www.docker.com/products/docker-desktop/)
2. 双击安装包，一路下一步
3. 安装完成后重启电脑
4. 启动 Docker Desktop，等待它初始化完成

优点：图形界面、自动管理 WSL2、开箱即用
缺点：商业使用需要付费许可证（个人/小团队免费）

### 方案二：WSL2 + Docker Engine（更轻量）

如果你已经有 WSL2，可以直接在 Linux 子系统里装 Docker：

```cmd
wsl --install -d Ubuntu
```

然后在 Ubuntu 里执行：

```bash
curl -fsSL https://get.docker.com | sh
sudo usermod -aG docker $USER
```

重新打开 WSL 终端就能用了。

优点：完全免费、资源占用少
缺点：需要通过命令行操作

## 结论

- 如果只是想快速跑起来，Docker Desktop 是最省心的选择
- 如果熟悉 Linux 或者想省资源，WSL2 方案更灵活
