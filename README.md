# Unicode 符号输入器

Windows 悬浮符号面板。启动后默认置顶，可以拖动标题栏或用图钉按钮切换置顶。实心图钉表示已置顶。

## 使用

1. 在目标应用中把光标放到需要输入的位置。
2. 在面板中选择分类，用滚轮浏览，再点击符号。浏览和点选会保留目标应用的焦点，并使用该输入框的选区和光标位置。
3. 「最近输入」保留最后发送的 30 个不同符号，单击即可再次输入。记录保存在当前用户的 `%LOCALAPPDATA%\UnicodeSymbolPicker\recent.json`。

右键点击任意字符即可收藏，再次右键取消。已收藏的方块带有星标，「收藏」分类可查看并输入全部收藏字符。

按住鼠标左键拖动方块可自定义排序，收藏、各分类及最近输入栏分别保存顺序。拖动到区域顶部或底部附近会自动滚动，插入位置发生变化时方块会平滑移动。搜索结果中的排序应用于「全部」区域，未出现在结果中的字符保留原位置。拖动操作会保留输入焦点，松开后保存排序。

标题栏的减号将面板最小化到任务栏。默认按 `Ctrl+Alt+空格` 可全局呼出并置顶，最小化或收进托盘后也有效。

在「设置」中，取消勾选「启用全局快捷键」可停用快捷键，已选组合会保留。点击「更改」并按下新组合，或按 Esc 取消录制。快捷键可以使用修饰键与普通按键的组合，也可以单独使用功能键（F12 除外）。如果无法注册新组合，会保留当前快捷键。

开启「关闭后保留在系统托盘」后，标题栏的关闭按钮会隐藏面板。单击托盘里的 Ω 图标可恢复，右键选「退出」可结束程序。该选项默认关闭。托盘选项、快捷键开关和已选组合会保存在 `%LOCALAPPDATA%\UnicodeSymbolPicker\settings.json`。

开启「登录 Windows 时启动」后，程序会随当前 Windows 账户登录启动。勾选「关闭后保留在系统托盘」后，可将自启动方式设为「显示窗口」或「仅在托盘」。启动方式会保存在 `settings.json`。手动打开程序会显示窗口，托盘里的面板也可通过单击 Ω 图标恢复。

设置页的「打开配置目录」可查看配置文件，收藏与排序存放在 `layout.json`，窗口和快捷键选项存放在 `settings.json`，最近输入记录存放在 `recent.json`。「重置所有排序」恢复普通分类、全部区域和最近输入的默认顺序，保留收藏及收藏栏的顺序。Windows 自启动开关由当前账户的登录启动项管理。

点击搜索框即可用键盘输入。搜索覆盖全部分类，支持中文名、官方英文名、正式别名、单个符号和十六进制编码。例如 `长破折号`、`EM DASH`、`U+03A9`、`0x2500` 或 `1D11E`。点击搜索结果会尝试恢复原窗口的焦点并插入字符。按 Enter 或 Esc 可直接回到原窗口，搜索结果会保留。

字符以小方块排列，可用滚轮上下浏览。所有方块都显示中文名，名称超出方块时会横向滚动。悬停可查看完整中文名、Unicode 官方英文名、编码及正式别名。本机字体缺少的字符标记为「无字形」，排在网格末尾，仍可按编码搜索和点击输入。

「空格与零宽」收录普通空格、全角空格、不换行空格、各类排版空格，以及字素连接符、变体选择符等默认不可见字符。零宽字符也保留在各自所属的分类中，例如 `U+034F` 同时列在「组合标记」里。

空格方块标注 Windows 采用 Segoe UI 排版时测得的宽度，以当前字号 `em` 为单位。系统会用可用字体补足缺字，例如欧甘文空格。悬停可查看适用的标称宽度。零宽字符标注为 `0 em`，如软连字符在断行时出现的连字符属于上下文效果。目标应用可能使用不同的字体或排版规则。

Windows 会将 Unicode 字符发送给当前前台应用。目标应用决定是否接收制表、换行等控制字符，以及是否支持组合标记。高权限窗口可能拦截来自普通权限程序的模拟输入。字符的显示效果取决于本机字体。

## 字符范围

内置 Unicode 18.0.0 数据，共 13,825 个字符。收录已分配的标点、数字、数学及其他符号、组合标记、空白、格式与控制字符，并额外收录希腊字母。排除其他 Unicode 字母、默认按 emoji 显示的码位、私用区、代理码位及未分配码位。保留默认按文本显示的 `©`、`♥` 等符号。制表和零宽字符等使用标签预览，组合标记以虚线圆作预览底字。

数据来源为 [Unicode Character Database 18.0.0](https://www.unicode.org/Public/18.0.0/ucd/)，许可证见 [Data/LICENSE-Unicode.txt](Data/LICENSE-Unicode.txt)。

中文名收录在 [Data/names-zh.tsv](Data/names-zh.tsv)。译名沿用常用字符已有名称，生僻音节、古文字字形编号及变体编号保留其区分信息。部分中文术语和译名取自 [wangruofeng/unicode-picker](https://github.com/wangruofeng/unicode-picker/tree/26f0dd9903e0f6f69d573de44bc6ab500dec960f)，许可证见 [Data/LICENSE-wangruofeng-unicode-picker.txt](Data/LICENSE-wangruofeng-unicode-picker.txt)。

## 运行与构建

从 [GitHub Releases](https://github.com/jsms2/UnicodeSymbolPicker/releases/latest) 下载 Windows 发行版 ZIP，完整解压后双击 `UnicodeSymbolPicker.exe`。需要 Windows 和 .NET 10 Desktop Runtime，运行时可从 [Microsoft .NET 下载页](https://dotnet.microsoft.com/download/dotnet/10.0) 获取。

在本目录中用 .NET 10 SDK 构建：

```powershell
dotnet build -c Release
```

构建文件位于 `bin\Release\net10.0-windows`。也可用 `dotnet publish -c Release --self-contained false -o release` 生成发布目录。复制到其他电脑时保留发布目录内的文件。内置字符库随程序集发布，构建和搜索都可以离线使用。需要重新生成字符库时，将官方的 [UCD.zip](https://www.unicode.org/Public/18.0.0/ucd/UCD.zip) 下载到本地并运行：

```powershell
python tools/build_catalog.py 路径\UCD.zip
```

## 许可证

原创代码采用 [MIT 许可证](LICENSE)。Unicode 数据和第三方译名分别遵循上文列出的许可证。
