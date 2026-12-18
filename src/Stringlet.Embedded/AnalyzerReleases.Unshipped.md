; Unshipped analyzer release
; https://github.com/dotnet/roslyn-analyzers/blob/main/src/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
STRINGLET100 | Stringlet.Embedded | Error | StringletAccessibility is not 'internal' or 'public'
STRINGLET101 | Stringlet.Embedded | Error | StringletNamespace is not a valid namespace
STRINGLET102 | Stringlet.Embedded | Error | C# language version too old for embedded Stringlet
STRINGLET103 | Stringlet.Embedded | Error | Required package reference missing (System.Memory, System.ValueTuple)
