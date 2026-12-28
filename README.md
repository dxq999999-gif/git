# X 媒体下载器

粘贴 X 或 Twitter 公开帖子链接，选择文件夹，批量保存图片、GIF 和 MP4 视频。

**[下载 Windows 单文件版 · XMediaSaver.exe](https://github.com/dxq999999-gif/git/releases/latest/download/XMediaSaver.exe)**　|　[版本记录与校验值](https://github.com/dxq999999-gif/git/releases)　|　[使用说明](使用说明.txt)

支持 64 位 Windows 10 / 11，需 .NET Framework 4.8。只需下载上面的 EXE，双击即可使用，无需安装 Git、Python 或 FFmpeg。

![X 媒体下载器窗口](src/preview.png)

## 使用方法

1. 在 X 的分享菜单中复制帖子链接，粘贴到输入框。批量下载时每行一条。
2. 点击「选择文件夹」设置保存位置。要保留动图原始 MP4，请取消勾选「将动图保存为 GIF」。
3. 点击「开始下载」或按 Ctrl + Enter。点击下载记录右侧的保存结果即可定位文件。

图片优先下载原图，视频优先选择码率最高的可用 MP4。程序会按作者、帖子编号和附件顺序命名，跳过同名文件。取消下载会保留已完成的文件。

## 支持范围与隐私

- 仅支持能公开读取的原帖附件。引用内容请使用原帖链接。私密帖、需要登录的内容、直播和站外视频可能无法下载。
- 程序将帖子编号发给 [FxTwitter](https://github.com/FxEmbed/FxEmbed/wiki/Status-Fetch-API) 获取媒体信息，文件直接从 X 的媒体服务器下载。无需账号或 Cookie。服务可用性会影响下载。
- GIF 转换在本机进行，输出宽度最多 960 像素，帧率为 15 帧/秒。转换失败时会保留 MP4。
- 请仅保存有权使用的内容。

## 从源码构建

在装有 .NET Framework 4.8 的 64 位 Windows 中，打开项目根目录的 PowerShell，运行以下命令。

```powershell
.\src\build.ps1
```

脚本会使用系统自带的 C# 编译器，生成 `X媒体下载器.exe` 并执行离线测试。首次构建会从 PyPI 获取指定的 Windows x64 版 [imageio-ffmpeg 0.6.0](https://pypi.org/project/imageio-ffmpeg/0.6.0/)，校验压缩包及 FFmpeg 的 SHA-256 后再打包。已有匹配的 `tools\ffmpeg.exe` 时可离线构建。

程序内置 [FFmpeg 7.1](https://github.com/FFmpeg/FFmpeg/tree/n7.1) 的 [Gyan Essentials 构建](https://www.gyan.dev/ffmpeg/builds/)，转换时作为独立进程运行。第三方许可见 [FFmpeg GPLv3](tools/COPYING.GPLv3.txt) 和 [imageio-ffmpeg BSD](tools/imageio-ffmpeg-LICENSE.txt)。
