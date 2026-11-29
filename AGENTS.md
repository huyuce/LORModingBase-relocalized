# Repository Guidelines

## Project Structure & Module Organization

This repository is a localized and adapted C# WPF tool for creating Library Of Ruina mods.

- `LORModingBase/` contains the main application solution, `LORModingBase汉化.sln`.
- `LORModingBase/LORModingBase/DM/` contains data loading, XML save paths, workspace setup, and localization helpers.
- `LORModingBase/LORModingBase/UC/` contains editor panels such as key pages, cards, buffs, stages, and enemies.
- `LORModingBase/LORModingBase/DLLEditor/` contains visual DLL editing and automatic DLL generation logic.
- `LORModingBase/LORModingBase/ResourceWorkShop/` stores bundled localization JSON, code block dictionaries, templates, and auto-generation presets.
- `LOR_Assembly-CSharp/` is a decompiled game reference project. Use it for API checks; avoid changing it unless intentionally updating references.
- `workshop/` contains example mod sources for compatibility comparisons.
- `原始发布/` contains the original upstream release for regression checks.

## Build, Test, and Development Commands

Build the main app in Release mode:

```powershell
& 'C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\MSBuild.exe' 'F:\CODE\LORModingBase-relocalized\LORModingBase\LORModingBase汉化.sln' /p:Configuration=Release /m
```

Use `rg "pattern" LORModingBase` for source searches. When editing DLL templates under `ResourceWorkShop/autoGenerateCodeBlock`, also compile the generated C# against the local game `LibraryOfRuina_Data/Managed` DLLs.

## Coding Style & Naming Conventions

Match the existing C# style: four-space indentation, PascalCase for classes and methods, camelCase for locals, and existing uppercase local constants where already used. Keep WPF control names consistent with current prefixes such as `Btn`, `Tbx`, `Lbl`, `Grd`, and `Lbx`. Prefer small, targeted edits over broad refactors.

## Testing Guidelines

There is no dedicated automated test suite. At minimum, run a Release build after code or XAML changes. For XML import/export changes, test with both newly created workspaces and imported mods from `workshop/`. For DLL-generation changes, verify the template compiles separately and confirm required dependencies in `ResourceWorkShop/resources/compileDependencies.json`.

## Commit & Pull Request Guidelines

Git history uses short, direct messages, often in Chinese, for example `修复了DLL编译问题`. Keep commits focused on one behavior change. PRs should include a short summary, affected editor pages or resource paths, build results, and screenshots for UI layout changes. Link issues or describe reproduction steps for bug fixes.

## Agent-Specific Instructions

Do not revert unrelated local changes. Treat `workshop/`, `LOR_Assembly-CSharp/`, and `原始发布/` primarily as references. Use `apply_patch` for manual source edits, and validate with MSBuild before reporting completion.
