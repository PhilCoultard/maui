using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.Maui.Controls.Xaml;
using FontSizeConverter = Microsoft.Maui.Controls.SourceGen.TypeConverters.FontSizeConverter;
using LayoutOptionsConverter = Microsoft.Maui.Controls.SourceGen.TypeConverters.LayoutOptionsConverter;

namespace Microsoft.Maui.Controls.SourceGen;

static class OnPlatformLiteralValidation
{
	internal static void SimplifyAndValidate(RootNode root, SourceGenContext context)
	{
		var simplifier = XmlTypeExtensions.CreateOnPlatformSimplifier(context.ProjectItem.TargetFramework, context.Compilation, context.XmlnsCache, context.TypeCache);
		Dictionary<ValueNode, (ElementNode Owner, XmlName Property, string Text)>? prunedLiterals = null;
		if (simplifier.Target is not null)
		{
			// Runtime inflation can construct views that SourceGen prunes. Save the original
			// destination of candidate literals before the simplifier changes the tree.
			root.Accept(new XamlNodeVisitor((node, parent) =>
			{
				if (node is ValueNode { Value: string text } literal && parent is ElementNode owner
					&& IsRetiredLiteral(text.Trim()) && node.TryGetPropertyName(owner, out var property))
					(prunedLiterals ??= [])[literal] = (owner, property, text.Trim());
			}), null);
			root.Accept(simplifier, null);
		}

		root.Accept(new XamlNodeVisitor((node, parent) =>
		{
			if (node is ValueNode literal)
				prunedLiterals?.Remove(literal);
			else if (node is ElementNode extension && (extension.XmlType.Name is "OnPlatform" or "OnPlatformExtension")
				&& parent is ElementNode owner && node.TryGetPropertyName(owner, out var property)
				&& !extension.Properties.TryGetValue("Converter", out _)
				&& extension.XmlType.TryResolveTypeSymbol(null, context.Compilation, context.XmlnsCache, context.TypeCache, out var extensionType)
				&& SymbolEqualityComparer.Default.Equals(extensionType, context.Compilation.GetTypeByMetadataName("Microsoft.Maui.Controls.Xaml.OnPlatformExtension")))
			{
				foreach (var entry in extension.Properties)
				{
					if (entry.Key.LocalName is "Default" or "Android" or "GTK" or "iOS" or "macOS" or "MacCatalyst" or "Tizen" or "WPF" or "WinUI")
						ValidateExtensionValue(entry.Value, owner, property, extension, context);
				}

				foreach (var entry in extension.CollectionItems)
					ValidateExtensionValue(entry, owner, property, extension, context);
			}
		}), null);

		if (prunedLiterals is not null)
		{
			foreach (var entry in prunedLiterals)
				Validate(entry.Key, entry.Value.Text, entry.Value.Owner, entry.Value.Property, entry.Key, context);
		}
	}

	static bool IsRetiredLiteral(string text)
		=> FontSizeConverter.GetRetiredName(text) is not null || LayoutOptionsConverter.GetRetiredName(text) is not null;

	static void ValidateExtensionValue(INode node, ElementNode owner, XmlName property, ElementNode extension, SourceGenContext context)
	{
		if (node is ValueNode { Value: string text } literal && IsRetiredLiteral(text.Trim()))
			Validate(literal, text.Trim(), owner, property, extension, context);
	}

	static void Validate(ValueNode literal, string text, ElementNode owner, XmlName property, BaseNode propertyValue, SourceGenContext context)
	{
		if (!InferOnIdiomTypeArgumentsVisitor.TryGetTargetType(context, owner, property, propertyValue, out _, out var converter))
			return;

		switch (converter?.ToFQDisplayString())
		{
			case "global::Microsoft.Maui.Controls.FontSizeConverter" when FontSizeConverter.GetRetiredName(text) is string fontSize:
				FontSizeConverter.ReportRetiredName(context, literal, text, fontSize);
				break;
			case "global::Microsoft.Maui.Controls.LayoutOptionsConverter" when LayoutOptionsConverter.GetRetiredName(text) is string layoutOption:
				LayoutOptionsConverter.ReportRetiredName(context, literal, layoutOption);
				break;
		}
	}
}
