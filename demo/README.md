# 两个可复现的小实验

在 Windows PowerShell 或 PowerShell 7 中，从仓库根目录运行下列命令。脚本使用 Windows 的 .NET Framework 4.x C# 编译器，无需安装 NuGet 包。

```powershell
.\demo\run.ps1
```

成功运行时，最后一行是 `11/11 fixture expectations matched.`。每行显示预设案例、算法输出和判定依据。修改预期或输入后，任一不符都会导致脚本报错。

### 实验一：让颜色相同，改变形状

程序在内存中生成五幅 960 × 540 的图像，交给原项目的 [GroundHazardVision](../project/src/GroundHazardVision.cs)。黄色轮廓和黄色填充椭圆会被检测到。同形的红圈、相近尺寸的金色矩形，以及移到界面顶栏的黄圈都会被排除。可以只改变 `OfflineDemo.cs` 中的颜色、坐标或半径，观察是哪条约束改变了结果。

### 实验二：让观察相同，改变历史

同样是看到敌方血条，首次观察时和进入交战后会得到不同的技能使用许可。程序向原项目的 [BattleMemory](../project/src/BattleMemory.cs) 按模拟时间依次提供六条观测，展示首次确认、许可过期、短时恢复和退出后清除。`permit` 表示此模块对近期交战证据的判断。两个实验独立运行，游戏主程序还会参考其他信号再作动作选择。

这些案例适合复核事先写下的规则。输入是固定的合成图形和人工事件序列，11 项结果不能用于估计真实场景准确率。
