# C# 原型源码

`src/` 收录本地 0.5.20 的 91 个 C# 文件，包含主程序、视觉模块、控制逻辑和原有检查。与发布清单比对后复制源码，公开副本中将部分检查引用的历史会话或素材编号替换为示例别名。源码保留原项目语境，方便从案例追到判断逻辑。

- [GroundHazardVision.cs](src/GroundHazardVision.cs) 从像素颜色、轮廓曲率、填充和区域位置识别地面提示。
- [BattleMemory.cs](src/BattleMemory.cs) 区分建立状态的证据和延续状态的证据，并处理过期和退出。
- [Vision.cs](src/Vision.cs) 生成可选目标，结合空间血条与名称位置排序。[EnemyPriority0520Checks.cs](src/EnemyPriority0520Checks.cs) 给出排序的边界条件。
- [FrameEvidenceArchive.cs](src/FrameEvidenceArchive.cs) 保存有限数量的帧与对应元数据。[Navigation.cs](src/Navigation.cs) 使用跨帧位移与地面观察决定继续前进或改向。

在 Windows PowerShell 或 PowerShell 7 中，从仓库根目录执行 `.\project\build-source.ps1` 可验证完整源码能够编译。输出在 `project/build/`，脚本仅编译。若要实际运行可复核的实验，使用 `.\demo\run.ps1`。完整原型的本地回归另使用游戏截图和图像模板；那些素材与本地运行记录未发布。
