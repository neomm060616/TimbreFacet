# TimbreFacet 0.1.4-alpha.4 阶段报告

2026-12-24 · 第四阶段实时音频分析与可视化工作台。

## 已实现

- 新增 `src/Analysis014.cs`，加入 `build.ps1` 的 `appFiles`；`src/Studio014.cs` 标准模式电平区下方接入分析面板；`src/Workspace014.cs` 在页面切换后刷新分析订阅/定时器。
- 真实数据源：调用原生 `TimbreFacetCore.dll` 的 `scopeSubscribe/scopeNext`（`visual.hpp` 的有界 32 块 ring，音频线程只写入，满时丢旧帧）；C# `AnalysisEngine014` 仅由 UI DispatcherTimer 拉取，不阻塞引擎。
- 波形：输入/输出 scope 样点（每块最多 480 帧），双轨/叠加显示在简洁模式；支持时间缩放、振幅缩放；显示当前为未做算法延迟补偿的未对齐视图。
- FFT：1024/2048/4096/8192 点、Hann/Hamming/Blackman/矩形窗、dBFS、平滑、时间/振幅缩放；显示输入/输出频谱与峰值保持；真实 FFT 全 bin 峰值检测。
- F0：对输入/输出最近 2048 样本做自相关检测，阈值与能量判断；无声帧返回 NaN，界面显示无声帧，不强制生成音高；代码保留 128 帧历史数组。
- 声谱图：1024 点 Hann STFT，约 80 时间列 × 48 对数频带，蓝白/热力/灰度配色；显示时间历史。
- 电平：Peak、RMS、削波计数、帧数、丢帧、动态范围估算；声谱图/分析计算耗时显示在视图。
- 控制：简洁/专业视图切换、关闭可视化、暂停观察、FFT/窗/频率/颜色/FPS 下拉，平滑/时间缩放/振幅缩放滑杆；离开实时页停止 UI 定时器；未开启分析时不订阅原生 scope。
- 无磁盘写入：分析过程不保存麦克风音频，仅读 ring。

## 实际验证

- `build.ps1 -Stage App`：exit 0。
- `tests\analysis014.ps1`：exit 0，使用探针注入已知正弦/静音验证 FFT 与 F0：
  - `PASS analysis view is created on realtime page`
  - `PASS analysis engine type present`
  - `PASS FFT input 440Hz sine peak=445.3125 Hz`
  - `PASS FFT output 660Hz sine peak=656.25 Hz`
  - `PASS F0 detected on sine`
  - `PASS silence keeps F0 as silent (NaN)`
  - `PASS analysis controls rendered`
- 截图：
  - `docs\alpha4\screenshots\analysis-simple.png`
  - `docs\alpha4\screenshots\analysis-pro.png`

注：440/660Hz 正弦峰值的偏差来自 48 kHz/2048 点 FFT 频率分辨率（约 23.4 Hz/bin，最接近 bin 445.3/656.25Hz）；这是探针的已知频率测试，不是实时设备录音。

## 未完成/未验证边界

- F0 目前只显示输入检测/输出重检测数值与历史数组，尚未绘制两条 F0 曲线；未在分析面板显示引擎目标 F0 与实际算法回退（原顶部状态/实时电平仍显示实际算法）。
- 频率坐标下拉项已接入配置，但 FFT/声谱图绘制尚未实现线性/对数坐标的实际切换；频率光标、FFT 峰值保持曲线绘制、削波标记未完整实现。
- 未实现声谱图外部分析、共振峰 F1/F2/F3、频谱质心/滚降、谐噪比、音域统计、参考音频对比、元音区间分析。
- 未实现 LUFS（未用 RMS 冒充）；动态范围/噪声底为简单估算，不能当标准测量。
- 未做与实时引擎的显式资源仲裁/暂停引擎试听；分析只是旁路读取 scope。
- 未做 15/30/60 FPS 的 CPU/GPU/内存/欠载对照压测与 5% 增幅目标验证；没有真实物理麦克风/扬声器时长测试、扫频/双音/真实语音测试。
- 分析面板为页内视图，不是独立导航页；当前时间/振幅缩放滑杆不持久化到 preferences（只在本次页面生效）。
- 画面绘制使用 WPF `DrawingContext`，未使用 WriteableBitmap；波形/FFT 每帧有少量数组分配，未达到零分配优化。

## 复现

```powershell
cd E:\实时变声器\软件\TimbreFacet-0.1.4-dev\源码
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Stage App -OutputRoot "$PWD\release" -RuntimeRoot "$PWD\build" -CredentialRoot "$PWD\vendor"
powershell -NoProfile -ExecutionPolicy Bypass -File .\tests\analysis014.ps1 -EvidenceDirectory "$PWD\docs\alpha4\screenshots"
```
