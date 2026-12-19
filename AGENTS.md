# Workspace Agent Instructions

- **Start here**: Read `PROJECT_CONTEXT.md` at the repository root before scanning or reading broad parts of the codebase. Only read specific source files needed for the current task.
- **Keep context current**: Whenever you add, modify, or fix entities, migrations, DI registrations, API endpoints, frontend features/routes, or resolve any item in Section 4, update `PROJECT_CONTEXT.md` concisely before finishing.
- **Preserve existing naming**: Keep existing quirky file/project names (`WeddingManager.Infraestructure`, `SuppierController.cs`, `IweddingTaskRepository.cs`) as-is unless the user explicitly asks to rename/refactor them.
- **DTO placement**: Always place new backend DTOs in `backend/WeddingManager.Application/DTOs/`.
