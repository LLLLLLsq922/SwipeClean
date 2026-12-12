# SwipeClean

SwipeClean 是一个使用 Unity 6.3 LTS 开发的竖屏、离线清洁解压游戏。当前处于 **M1 手感原型后期**，Android 验收候选版为 `0.1.11`，两关可玩。两关已通过一台 Android 真机的 OpenGLES 3 与 Vulkan 回归。详见[开发与测试进度](Documentation/DevelopmentStatus.md)。

## 当前开发基线

- Unity `6000.3.23f1`（revision `09d2ecc7fb28`）
- Universal Render Pipeline `17.3.0`
- Input System `1.20.0`
- Unity Test Framework `1.6.0`
- 目标平台：Android / iOS，Portrait，IL2CPP，ARM64

Localization `1.5.13` 按设计保留为 M2 内容管线依赖；当前 M1 原型尚无字符串表或本地化资源，因此未提前加入运行时依赖。

## 第一次打开

1. 在 Unity Hub 登录并激活 Unity Personal 或组织许可证。
2. 将仓库目录作为已有项目打开。
3. 等待 Package Manager 完成依赖解析。
4. 执行菜单 `SwipeClean > Project > Configure Project`。
5. 打开 `Assets/SwipeClean/Scenes/Boot.unity` 并进入 Play Mode。

从首页进入第 1 关，用超细纤维干布擦除指纹油膜，达标后可查看清洁前后对比并进入第 2 关。第 2 关可以用干布擦灰，也可以按住并拖动气吹，将薄灰推出玻璃边缘。画面和声音由程序生成，用于验证手感和流程。

## 命令行

```powershell
$unity = 'D:\Unity\Hub\Editor\6000.3.23f1\Editor\Unity.exe'
& $unity -batchmode -projectPath 'D:\ChatGPT\SwipeClean' -runTests -testPlatform EditMode -testResults 'TestResults\editmode.xml'
& $unity -batchmode -force-d3d11 -projectPath 'D:\ChatGPT\SwipeClean' -runTests -testPlatform PlayMode -testResults 'TestResults\playmode.xml'
& $unity -batchmode -nographics -projectPath 'D:\ChatGPT\SwipeClean' -executeMethod SwipeClean.Editor.Build.BuildCommand.BuildAndroidM1Candidate -quit
```

更完整的环境信息、目录约定和验证方式见 [Documentation/DevelopmentEnvironment.md](Documentation/DevelopmentEnvironment.md)。
各需求域的完成项和待验证项见[开发与测试进度](Documentation/DevelopmentStatus.md)，真机数据和复测步骤见 [M1 验收记录](Documentation/M1Acceptance.md)。

## 规范文件

- `SwipeClean_MVP_完整需求分解.md`
- `SwipeClean_MVP_详细设计与开发规格.md`

污渍系统（干/湿双相态、14 子类、64 种物质）的专项文档：

- [Documentation/污渍系统需求文档.md](Documentation/污渍系统需求文档.md)：术语、范围、64 种物质需求、83 条 `REQ-STAIN-###` 与 20 条非功能需求。
- [Documentation/污渍系统可行性分析文档.md](Documentation/污渍系统可行性分析文档.md)：基于 M1 真实代码的能力盘点、性能/内存/跨平台评估、16 条 `RISK-STAIN-###` 与验证计划。
- [Documentation/污渍系统设计文档.md](Documentation/污渍系统设计文档.md)：分类与数据模型、64 张物质卡、相变状态机、效果矩阵、Shader 通道与 Pass 改造、12 关编排、迁移路线。

清洁用品系统（12 工具类、10 擦拭材质、9 档喷雾、37 项用品）的专项文档：

- [Documentation/清洁用品需求文档.md](Documentation/清洁用品需求文档.md)：术语、范围、10 种擦拭材质与辅助用品需求、108 条 `REQ-TOOL-###` 与 31 条非功能需求。
- [Documentation/清洁用品可行性分析文档.md](Documentation/清洁用品可行性分析文档.md)：M1 代码能力盘点、性能/内存/跨平台评估、22 条 `RISK-TOOL-###` 与验证计划。
- [Documentation/清洁用品设计文档.md](Documentation/清洁用品设计文档.md)：数据模型、37 张用品卡、37×14 适配矩阵、工具状态与切换状态机、输入交互、12 关投放、迁移路线，以及跨文档勘误（附录 D）。
