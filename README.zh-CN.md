<p align="right"><b>简体中文</b> | <a href="README.md">English</a></p>

# ScriptableFlow

> 英文版为项目主文档；本中文版为其对照翻译，内容更新可能略有滞后。

基于 Unity ScriptableObject 的编辑器流程编排框架：把打包等重复操作做成可组合、可复用的流程资产，双击资产即可执行整条流程。

本项目原为团队内部工具，历经三年的持续迭代改进与实际使用，为作者与团队节省了大量的时间与注意力消耗。原始版本基于 Odin Inspector。当前项目为去掉 Odin Inspector 依赖后的重写版本，并已取得公开发布的授权。

## 为什么需要它

### 相对于 Unity 的传统打包方案（Ctrl + Shift + B）

传统 Build Settings 只有一套全局配置——切平台、换客户都要手动改设置。本工具的每个构建都是独立的流程资产：

- 多套构建配置并存：不同平台、不同客户各建一条流程资产，互不干扰
- 构建号自动递增，产物目录结构化命名（产品名_信息_类型_平台_Build号），并写入 `BuildInfo.txt` 构建元数据
- 打包前后的操作（转表、拷贝、清理调试符号、压缩、上传）挂载在同一条流程里自动执行，无需手动按顺序操作或编写构建回调
- 双击流程资产即执行整条流水线；Pipeline Runner 先预览执行计划，再一键运行
- 每个流程资产记录上次执行时间与结果，出问题可回溯

### 相对于 Unity 6+ 的 Build Profile 方案

- 前后流程为预置可复用的资产（清理调试符号、压缩、差分包、上传），无需逐项目编写 Build Action 代码
- 流程间自动传递参数：构建产物路径直接流入压缩、上传流程（Build Actions 之间无共享上下文）
- 构建号自增与结构化产物命名；Build Profiles 无构建号概念（6.7 的自定义构建位置仅可选目录）
- 流程资产可跨项目复用；Pipeline Runner 可预览整条执行计划后一键执行
- 支持 Unity 2021.3+（Build Profiles 需 Unity 2023.2+）

### 相对于自己写打包脚本

- 配置在 Inspector 里完成：非程序员也能调整与执行，改配置无需改代码、无需重新编译
- 预置常用流程（构建、复制、清理调试符号、压缩、差分包、Shell），不必从零编写
- 统一的链式执行语义：任一步骤失败自动中断并明确报错，流程间自动传递产物路径——这些在 raw 脚本里每个项目都要重新发明
- 常见坑已内置处理：.meta 同步、路径含空格、pwsh→powershell 回退、Unity 管理目录判断
- 执行与观测体验：Pipeline Runner 预览整条计划（含循环引用检测）、双击资产即执行、上次执行结果留存、完成后任务栏闪烁提醒
- 每个流程既是独立资产也可组合复用，可跨项目版本化共享

## 打包之外

框架的本质是"把编辑器里重复执行的操作资产化"，构建只是预置流程最全的一条线。同样的机制也适用于打包之外的场景：

- **配置转表**：策划在 Excel/CSV 里改完表，双击流水线跑完转换——`ExecuteShellCmd` 调外部转换脚本（xlsx → bytes/JSON），`CleanUpDir` 清旧表，`CopyFiles` 把结果拷进 StreamingAssets（目标在 Assets 下时自动 Refresh）。全程无需打开代码
- **StreamingAssets 内容切换**：为不同环境（开发/测试/正式）或不同渠道各建一条 `FlowSequence`：先清掉当前配置目录，再拷入对应环境的配置文件——双击即切换，替代手动来回替换文件
- **产物生成与查看**：自定义流程产出报告、图表、可视化地图后，实现 `GetGeneratedFilePath()` 即可在 Inspector 里"打开生成文件"（HTML 用浏览器打开，即点即看）
- **批量资产运维**：目录清理（`CleanUpDir`）、压缩归档（`CompressAndCopy`）、外部工具批处理（`ExecuteShellCmd`）——任何"定期要手动来一遍"的编辑器操作都可以沉淀成资产复用

## 特性

### 整体特性

- 流程系统基于 Unity ScriptableObject
- 流程作为编辑器资产，可自由在 Assets 目录下移动、复制
- 每个流程可单独执行，也可配置前处理、后处理流程列表，方便在 Inspector 里组合不同流程
- 预置 8 个常用流程（构建、目录复制、复制进构建目录、清理、调试符号清理、压缩、差分包、Shell 命令）与序列容器 `FlowSequence`，完整列表见[内置流程](#内置流程)
- 流程之间可传递参数、结果。如构建流程可向下游传递是否成功、构建产物目录等信息，被后续的压缩流程使用
- 用户创建自己的流程
- 无外部依赖

### 构建流程 (BuildScript)

UnityScriptableFlow 内置的构建流程（BuildScript）增强了 Unity 构建的功能，方便用户结合其他流程，搭建自己的构建流水线；也方便一个项目里拥有多个不同配置的构建流程，如为不同平台、不同客户分别打造各自的发布流程。每个构建流程可以配置：

- 构建输出目录（`BuildResultPath`）
- 加入的场景（列表下方 "Add Scene..." 按钮弹出文件选择器选取场景，自动转为项目相对路径追加；项目外场景拒绝并警告）
- 场景列表校验：执行前快速失败并一次性列出全部无效条目（空项 / 文件不存在 / 非 .unity / 项目外路径 / 重复），Inspector 同步显示警告，`ValidateScenes` 静态方法供 Agent 预检
- 打包平台（Windows 64 / Windows / Android 等）
- Development 构建开关（对应 Debug/Release 类型与调试相关构建选项）
- 等待调试器（构建出的 Player 启动后挂起，等待调试器附加后再继续）
- 构建号（每次成功构建后自动递增；可选择是否出现在产物目录名中）
- 产品名覆盖（构建时临时替换 `PlayerSettings.productName`，无论成败都会恢复原值）
- 附加信息（作为产物命名的一段，如 hotfix、渠道名）
- 指定构建产物命名规则
- 前处理、后处理流程列表

构建成功后还会在产物目录写入 `BuildInfo.txt`（构建号、日期、附加信息）；资产右键菜单提供 "Open Build Folder" 直接打开输出目录。

### Shell 命令 (ExecuteShellCmd)

- 执行 PowerShell 命令或脚本（优先 pwsh，未安装时自动回退 powershell）
- 上游流程的数据可自动转成 PowerShell hashtable 传给脚本：构建号、构建产物路径等信息直接可用
- 默认 DryRun：只打印命令不执行，防止误操作
- 常用位置：流水线末端上传产物，或调用外部工具（转表、签名、混淆等）

### 差分包 (CreateDiffPacket)

- 调用外部差分脚本（PowerShell），自动传入新旧路径与输出路径
- 基线自动滚动：首次运行把当前构建记为基线（持久保存），之后每次自动与上一次构建差分
- 适合热更、补丁式发布

### 调试符号清理 (DeleteDebugSymbols)

- 预置验证过的安全模式：IL2CPP 备份符号（`*_BackUpThisFolder_ButDontShipItWithYourGame`）、Burst 符号（`*_BurstDebugInformation_DoNotShip`）、`Symbols`（GameAssembly 的调试 PDB）
- 模式规则类 gitignore：不含 `/` 匹配任意层级的目录名，含 `/` 按构建目录下的相对路径整体匹配
- 只清理发布不需要的调试数据，不碰运行时必需文件（如 `il2cpp_data` 内的 `global-metadata.dat`）

## 核心概念

术语约定：**流程** = 一个可执行的资产单元（内置或自定义，序列容器也是流程）；**步骤** = 执行链上的环节（前处理步骤、"任一步骤失败"等）。

| 概念 | 一句话 |
|---|---|
| `ScriptableFlowBase` | 所有流程的基类：`PreProcesses → 自身 → PostProcesses` 链式执行，任一环失败即中断；执行前环检测（发现循环引用即拒绝、零副作用）+ 递归深度保护兜底；取消令牌、上次执行结果记录 |
| `FlowResult` | 流程间传递的上下文：`Success` / `ErrorMessage` / `Data` 字典（跨流程传参，如 `BuildPath`）；共享键集中在 `FlowResultKeys` |
| `FlowSequence` | 序列容器：把若干流程资产按顺序串成一个整体流程 |

执行链与前处理 / 自身 / 后处理的顺序——`FlowResult` 在流程间依次传递，任一步骤失败即整链中断：

```mermaid
flowchart LR
    run([执行：双击 / Inspector 执行 / Pipeline Runner]) --> p1[前处理 ①]
    p1 -->|FlowResult| p2[前处理 ②]
    p2 -->|FlowResult| main["自身 ExecuteInternal<br/>（例：构建，写入 BuildPath）"]
    main -->|FlowResult| q1[后处理 ①]
    q1 -->|FlowResult| q2[后处理 ②]
    q2 --> done([完成：记录时间与结果])
    p1 -. 失败 .-> abort([返回失败原因，整链停止])
    main -. 失败 .-> abort
    q2 -. 失败 .-> abort
```

### FlowSequence（流程序列）

右键 `Create → Scriptable Flow → Process Sequence` 创建的就是它（资产文件名默认 `FlowSequence`）。它不只是"把流程串起来"，还有几条值得知道的语义：

- 序列按顺序执行 `Processes` 列表中的各流程；某个流程失败后，后续流程自动跳过，整条返回失败原因
- **何时用 FlowSequence、何时用 Pre/Post**：想作为一条独立可执行的流程（Pipeline Runner 里列为根、双击即跑、可跨项目复用）→ 用 FlowSequence；想让某些流程只在某个流程前后运行（构建前转表、构建后压缩）→ 挂那个流程的 `PreProcesses` / `PostProcesses`
- 两者可混用：序列可以被挂进其他流程的前后处理里嵌套组合；执行前做环检测（Pipeline Runner 预览标记并禁用执行，Runner API 派发即拒绝），递归深度保护兜底
- 只有 BuildScript 和 FlowSequence 会作为可执行根出现在 Pipeline Runner 里——非构建类流程想单独可执行，包进 FlowSequence 即可

## 安装

要求 Unity 2021.3+，无外部依赖。

**方式一：嵌入 Packages/**
把本仓库克隆/复制到目标工程的 `Packages/` 目录下（开发期用 junction 直连源仓库即可）。

**方式二：UPM git URL**
`Package Manager → Add package from git URL` 填入仓库地址，或在工程 `Packages/manifest.json` 的 `dependencies` 里加：

```json
"scriptable_flow": "https://github.com/Barbarbarbarian/UnityScriptableFlow.git"
```

## 快速开始

1. `Create → Scriptable Flow → Custom Build Script` 新建构建资产，配 `BuildResultPath`（构建输出目录）、`TargetPlatform`（打包平台）；`Scenes` 场景列表可手动填路径，或点列表下方的 "Add Scene..." 按钮从文件选择器追加
2. `PreProcesses` 列表加一个 `CopyFiles`（`Create → Scriptable Flow → Copy Files From Folder`）：把配置目录拷进 `Assets/StreamingAssets`
3. `PostProcesses` 列表依次放 `DeleteDebugSymbols` → `CompressAndCopy` → `ExecuteShellCmd`
4. `Tools → Pipeline Runner` 预览整条计划（前处理 → 构建 → 后处理），点 "Run" 执行

在 Sandbox 工程里配置完成的实际效果（DemoBuild 资产 + Pipeline Runner 预览）：

![DemoBuild 资产：构建配置、前/后处理列表与 Add Scene 场景选择按钮](Documentation~/images/buildscript-inspector.png)

![Pipeline Runner 预览的执行计划：前处理 → 构建 → 后处理](Documentation~/images/pipeline-runner-preview.png)

## 内置流程

| 流程 | 作用 |
|---|---|
| `BuildScript` | 调 BuildPipeline 打包；输出目录自动命名（产品名_信息_类型_平台_Build号），BuildNum 自增，写 `BuildInfo.txt`，结果（含 `BuildPath`）传给下游 |
| `CopyFiles` | 目录复制（典型：拷进 `Assets/StreamingAssets`）；支持扩展名过滤、递归、复制前清理、`.meta` 同步 |
| `CopyToBuild` | 把目录复制进上游构建出来的目录（依赖 `Data["BuildPath"]`） |
| `CleanUpDir` | 按扩展名删文件（连 `.meta` 一起） |
| `DeleteDebugSymbols` | 按模式删调试符号目录（`*_BackUpThisFolder_ButDontShipItWithYourGame`、`*_BurstDebugInformation_DoNotShip`、`Symbols`） |
| `CompressAndCopy` | 把构建产物压成 zip（可加 24h 制时间戳命名）；产物路径写入 `Data["ZipPath"]` |
| `CreateDiffPacket` | 调外部 PowerShell 脚本打差分包；`OldDir` 自动滚动为本次构建，下次即生效 |
| `ExecuteShellCmd` | 执行 pwsh 命令（未装时回退 powershell）；可把上游 Data 转 PS hashtable 传参；默认 `DryRun` 只打印 |
| `FlowSequence` | 序列容器：把若干流程资产按顺序串成一条整体流程（见核心概念） |

## 编辑器集成

- **Pipeline Runner**（`Tools/Pipeline Runner`）：列出项目里所有可作为根的流程资产（BuildScript / FlowSequence），递归展开成按前处理 / 本体 / 后处理分段的执行计划预览；检测到循环引用时标记并禁用执行，一键运行
- **Inspector**：任何流程资产面板下方有 "Run" 按钮和上次执行时间/结果；实现了 `GetGeneratedFilePath()` 的流程额外显示 "Open Generated File" 按钮（HTML 用浏览器打开，其他在资源管理器中定位选中）
- **双击执行**：Project 面板双击流程资产 → 确认框 → 直接执行
- `[FolderPath]` / `[FilePath]` 字段带 `...` 浏览按钮（默认存项目相对路径）、`[ShowIf]` 条件显示
- 流水线跑完 Windows 任务栏闪烁提醒

## Agent / UnityUse 使用

除 GUI 外，所有流程可经静态 API `ScriptableFlowRunner` 驱动，配合 [UnityUse](https://github.com/Barbarbarbarian/UnityUse)（Unity 编辑器 CLI / UCMD 自动化工具）全程无人值守执行。包内自带两个 Addon，装好即被 `list_addons` 发现：

```bash
# 发现可执行流程（含用途摘要：用户写的 Description，缺省回退类型说明）
UnityUse execute_script Packages/scriptable_flow/Addons/list_flows.ucmd

# 看某条流程完整链路（前处理 → 根 → 后处理，每步带说明与实际配置；max_depth 控制展开深度，超界的子链以 "truncated" 条目标记）
UnityUse execute_script Packages/scriptable_flow/Addons/describe_flow.ucmd --args '{"asset_path":"Assets/FlowDemo/DemoBuild.asset", "max_depth": 32}'

# 派发执行（立即返回 jobId，长流程不阻塞调用方）
UnityUse execute_script Packages/scriptable_flow/Addons/run_flow.ucmd --args '{"asset_path":"Assets/FlowDemo/DemoBuild.asset"}'

# 收集结果（完成时 Console 打 "[ScriptableFlow] DONE {json}" marker，含 success/durationSec/Data）
UnityUse await_log --filter "ScriptableFlow DONE" --since "<派发时刻>" --timeout 600
```

流程资产可填 `Description` 字段说明用途；未填写时 API 以类型级说明（`TypeHint`）回退。`Describe(path)` 展开含前/后处理的完整链路，每步内联**该资产的实际配置值**（`ConfigSummary`——内置步骤精选字段，自定义步骤由基类反射自动内联公共字段），供 Agent 派发前理解"这条流程对什么输入做什么"。`ToString()` 输出同样摘要，日志与 `log()` 渲染自动可读。

Runner 驱动的执行自动进入 **Headless 模式**：跳过可取消进度条与逐步确认对话框（`DeleteDebugSymbols` 的 `RequireConfirmation`、`ExecuteShellCmd` 的 `PauseOnFinished` 在此模式下被忽略），不会因模态 UI 卡住无人值守会话；并带并发互斥与编译期拒绝启动护栏。短流程也可用同步 API `ScriptableFlowRunner.Run(path)` 直接拿 `FlowResult` 返回值。

> 注意：Addon 发现要求本包以嵌入/junction 方式位于 `Packages/` 下；经 Package Manager（git URL / registry）安装时包在 `Library/PackageCache`，UnityUse 不扫描该目录——可把 `Addons/` 下的 `.ucmd` 复制到工程内任意位置使用（API `ScriptableFlowRunner` 不受影响）。

## 写自定义流程

```csharp
[CreateAssetMenu(fileName = "MyFlow", menuName = "Scriptable Flow/My Flow")]
public class MyFlow : ScriptableFlowBase {
    protected override FlowResult ExecuteInternal(FlowResult input, IProgress<float> progress, CancellationToken ct) {
        // 从上游取参数：input.Data[FlowResultKeys.BuildPath]
        // ……做事……
        // 向下游传结果：input.Data["MyOut"] = "...";
        return input;   // 失败：return FlowResult.Fail("原因")
    }

    // 可选：声明单一产物路径后，Inspector 会显示"打开生成文件"按钮
    // public override string GetGeneratedFilePath() => "Builds/report.html";
}
```

声明 `GetGeneratedFilePath()` 返回产物路径（绝对或项目相对均可）后，Inspector 会多出"打开生成文件"按钮：HTML 文件用系统默认浏览器打开（即点即看），其他文件在资源管理器中定位选中（不会误开二进制）；文件尚未生成时点击只提示"先执行一次"。该方法在 Inspector 每次重绘时求值，可直接引用序列化字段——配置变了，按钮指向自动跟随。

约定与注意事项：

- Data 键统一走 `FlowResultKeys` 常量；既有键（如 `BuildPath`）名称保持稳定
- 异常由基类兜成 `FlowResult.Fail`，不会中断编辑器；Console 里有完整堆栈
- Pre/Post 嵌套与序列组合的用法见核心概念的 FlowSequence 小节

## 示例流水线

以"为不同客户打包不同平台"为例：

- 客户 A：MainMenu + A + C 场景，仅 Windows
- 客户 B：MainMenu + B + C 场景，Windows + macOS 双平台

为每个构建各建一个 BuildScript 资产，差异只在场景与平台（`AdditionalInfo` 顺手配上客户名，产物目录自动带上：`游戏名_ClientA_Debug_StandaloneWindows64_Build12`）：

| 构建资产 | 场景 | 平台 |
|---|---|---|
| `Build_A` | MainMenu、A、C | Windows 64 |
| `Build_B_Win` | MainMenu、B、C | Windows 64 |
| `Build_B_Mac` | MainMenu、B、C | macOS |

**前处理**（按客户各建一份）：

- `GenAppConfig`（自定义流程）：生成该客户的 AppConfig
- 转表流程：调配置工具转换该客户的配置表，结果拷进 `Assets/StreamingAssets`

**后处理**（通用流程共享资产，配置一次三处复用；手册按客户各一份）：

- `DeleteDebugSymbols`：剥离调试符号（三个构建引用同一资产）
- `CopyToBuild`：把该客户的使用手册复制进构建目录——源目录按客户各配一份，目标构建目录自动来自上游 `BuildPath`
- `CompressAndCopy`：把构建目录打成 zip——同样自动接收 `BuildPath`

```mermaid
flowchart LR
    subgraph pre["前处理（按客户各一份）"]
        cfgA["客户A：GenAppConfig + 转表"]
        cfgB["客户B：GenAppConfig + 转表"]
    end

    subgraph builds["构建资产"]
        buildA["Build_A<br/>MainMenu+A+C · Win64"]
        buildBW["Build_B_Win<br/>MainMenu+B+C · Win64"]
        buildBM["Build_B_Mac<br/>MainMenu+B+C · macOS"]
    end

    cfgA --> buildA
    cfgB --> buildBW
    cfgB --> buildBM

    buildA -->|"Data: BuildPath"| sym["DeleteDebugSymbols<br/>剥离调试符号（共用）"]
    buildBW -->|"BuildPath"| sym
    buildBM -->|"BuildPath"| sym

    sym --> manA["CopyToBuild：手册 A（客户A 一份）"]
    sym --> manB["CopyToBuild：手册 B（客户B 一份）"]

    manA --> zip["CompressAndCopy<br/>压缩 zip（共用）"]
    manB --> zip
```

Pipeline Runner 会列出三条完整的执行计划（各自按配置展开），逐条点 "Run" 执行，或直接双击对应的构建资产。

## 已知限制

- 进度/取消：只有流程主动调 `progress.Report()` 才会出现可取消进度条，内置流程均未接通
- 双击资产 = 执行确认框，不再打开 Inspector（设计取舍）
- Shell 流程 Windows 优先（pwsh → powershell 回退）；"打开生成文件"的 explorer 定位仅 Windows

## License

MIT — 详见 [LICENSE](LICENSE)。