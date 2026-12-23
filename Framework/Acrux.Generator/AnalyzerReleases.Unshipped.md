; Unshipped analyzer release
; https://github.com/dotnet/roslyn/blob/main/src/RoslynAnalyzers/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md

### New Rules
Rule ID | Category | Severity | Notes
--------|----------|----------|-------
ACRUX001 | Acrux.Generator | Error | Acrux view markup must be valid
ACRUX002 | Acrux.Generator | Error | Acrux view types must resolve
ACRUX003 | Acrux.Generator | Error | Acrux view properties must resolve
ACRUX004 | Acrux.Generator | Error | Compiled bindings must be valid
ACRUX005 | Acrux.Generator | Error | Acrux markup must use supported constructs
ACRUX006 | Acrux.Generator | Warning | StyleInclude sources must resolve to included XAML assets
ACRUX007 | Acrux.Generator | Warning | XAML members must be whitelisted base members
ACRUX008 | Acrux.Generator | Warning | XAML elements must be whitelisted base members
ACRUX009 | Acrux.Generator | Warning | Styled-property enums clients cannot name must declare an explicit underlying type
ACRUX010 | Acrux.Generator | Error | x:DataType view models must be observable (INotifyPropertyChanged)
ACRUX011 | Acrux.Generator | Error | [PreviewWith] values must fit their member
ACRUX012 | Acrux.Generator | Error | XAML event handlers must name a compatible method of the x:Class
ACRUX020 | Acrux.Generator | Error | Shipped members gone from their type must have an Acrux.Extensions replacement
ACRUX021 | Acrux.Generator | Error | Shipped members must have only one Acrux.Extensions replacement
ACRUX022 | Acrux.Generator | Warning | Members of types Avalonia also has must be Avalonia's (or whitelisted)
ACRUX023 | Acrux.Generator | Error | Client API members must require the optional modules they name
ACRUX024 | Acrux.Generator | Error | Overrides of VisualElement's released pointer hooks must move to Avalonia's On* methods
ACRUX025 | Acrux.Generator | Error | [GeneratedViewLocator] classes must be partial, top-level IDataTemplates with one view per view model
