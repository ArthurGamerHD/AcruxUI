// Design time only (AcruxIntellisense.props): tells Rider's XAML engine which CLR namespaces the Acrux XML namespace
// covers, so views get completion, Ctrl+click and find usages. The view generator does its own resolution.
using Avalonia.Metadata;

[assembly: XmlnsPrefix("https://github.com/ArthurGamerHD/AcruxUI", "acrux")]
[assembly: XmlnsDefinition("https://github.com/ArthurGamerHD/AcruxUI", "Acrux.Controls")]
[assembly: XmlnsDefinition("https://github.com/ArthurGamerHD/AcruxUI", "Acrux.Controls.Primitives")]
[assembly: XmlnsDefinition("https://github.com/ArthurGamerHD/AcruxUI", "Acrux.Controls.Shapes")]
[assembly: XmlnsDefinition("https://github.com/ArthurGamerHD/AcruxUI", "Acrux.Controls.Documents")]
[assembly: XmlnsDefinition("https://github.com/ArthurGamerHD/AcruxUI", "Acrux.Layout")]
[assembly: XmlnsDefinition("https://github.com/ArthurGamerHD/AcruxUI", "Acrux.Styling")]
[assembly: XmlnsDefinition("https://github.com/ArthurGamerHD/AcruxUI", "Acrux.Media")]
[assembly: XmlnsDefinition("https://github.com/ArthurGamerHD/AcruxUI", "Acrux.Data")]
[assembly: XmlnsDefinition("https://github.com/ArthurGamerHD/AcruxUI", "Acrux.Data.Converters")]
[assembly: XmlnsDefinition("https://github.com/ArthurGamerHD/AcruxUI", "Acrux.Interactivity")]
[assembly: XmlnsDefinition("https://github.com/ArthurGamerHD/AcruxUI", "Acrux.Animation")]

// Stand-ins for markup Acrux parses itself ({Binding}, {TemplateBinding}, {DynamicResource}, {StaticResource},
// Design.DataContext, the <Styles> root of style files), from the design-time Avalonia.Base stub.
[assembly: XmlnsDefinition("https://github.com/ArthurGamerHD/AcruxUI", "Avalonia.Data", AssemblyName = "Avalonia.Base")]
[assembly: XmlnsDefinition("https://github.com/ArthurGamerHD/AcruxUI", "Avalonia.Markup.Xaml.MarkupExtensions", AssemblyName = "Avalonia.Base")]
[assembly: XmlnsDefinition("https://github.com/ArthurGamerHD/AcruxUI", "Avalonia.Controls", AssemblyName = "Avalonia.Base")]
[assembly: XmlnsDefinition("https://github.com/ArthurGamerHD/AcruxUI", "Avalonia.Styling", AssemblyName = "Avalonia.Base")]
