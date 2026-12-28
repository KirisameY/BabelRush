# BabelRushRecast — Agent Entry Rules

- 动代码或整理代码前**必须**严格遵守 `.agent/CONVENTIONS.md`（若当前工具未自动展开下方 `@[...]` 内联引用，请主动读取 `.agent/CONVENTIONS.md` 与 `.agent/README.md`）。
- 改动架构或跨层接口前阅读 `.agent/ARCHITECTURE.md`。
- 构建与测试严格按 `.agent/WORKFLOW.md` 执行（直接运行测试 `.exe`，勿用 `dotnet test`；仅在受限 DSH 沙箱时另看 `.agent/DSH-ENV.md`）。
- 更新 `.agent/` 文档时严格遵守 `.agent/MAINTENANCE.md`。
- 分阶段任务与常规开发阶段完成并通过验证后，按 `.agent/WORKFLOW.md` 约定为每个阶段分别同步更新受影响的 `.agent/` 文档并各自提交一次 git commit（不要自行 push）。
- 注意：下方内联展开的 `.agent/README.md` 中未带目录前缀的相对链接均位于 `.agent/` 目录下。

@[Overview](.agent/README.md)

@[Conventions](.agent/CONVENTIONS.md)
