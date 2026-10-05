# Resolve Stale XAML Compiler File Lock

## Scope

Resolve the `Microsoft.UI.Xaml.Markup.Compiler` lock on the intermediate XAML assembly for the WinUI x64 Debug build without changing application source or project settings.

## Steps

1. Inspect the reported process and file lock context. Verify: identify the exact locking process and whether it still belongs to this project build.
2. End only the stale compiler process and clear only the affected intermediate XAML output if needed. Verify: the target file is no longer locked.
3. Run the x64 Debug build. Verify: the compiler lock error does not recur.
