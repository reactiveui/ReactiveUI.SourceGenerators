; Unshipped analyzer releases
; https://github.com/dotnet/roslyn-analyzers/blob/main/src/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
RXUISG0023 | ReactiveUI.SourceGenerators.CodeFixers.ReactiveAttributeMisuseAnalyzer | Error | A dependent notification must name a readable instance property
RXUISG0024 | ReactiveUI.SourceGenerators.CodeFixers.ReactiveCommandAnalyzer | Error | Commands require an unambiguous observable condition
RXUISG0025 | ReactiveUI.SourceGenerators.CodeFixers.ReactiveCommandAnalyzer | Error | Commands must introduce unique member names
RXUISG0026 | ReactiveUI.SourceGenerators.CodeFixers.ReactiveCommandAnalyzer | Error | A command name override must be a valid identifier
RXUISG0027 | ReactiveUI.SourceGenerators.CodeFixers.ReactiveFieldAnalyzer | Warning | Write through the generated property to notify subscribers
RXUISG0028 | ReactiveUI.SourceGenerators.CodeFixers.ReactiveFieldAnalyzer | Hidden | Declare a reactive partial property in source
RXUISG0029 | ReactiveUI.SourceGenerators.CodeFixers.ViewRegistrationAnalyzer | Warning | View registration attributes disagree
RXUISG0030 | ReactiveUI.SourceGenerators.CodeFixers.ViewRegistrationAnalyzer | Warning | [RegisterView] view model is ambiguous
