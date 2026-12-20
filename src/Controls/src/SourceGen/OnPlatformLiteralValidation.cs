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
		Dictionary<ValueNode, (ElementNode Owner, XmlName Property, BaseNode PropertyValue, string Text)>? prunedLiterals = null;
		if (simplifier.Target is string platform)
		{
			// Runtime inflation can construct views that SourceGen prunes. Save the original
			// destination of candidate literals before the simplifier changes the tree.
			root.Accept(new XamlNodeVisitor((node, parent) =>
			{
				if (node is ValueNode { Value: string text } literal && parent is ElementNode owner
					&& IsRetiredLiteral(text.Trim()) && node.TryGetPropertyName(owner, out var property))
					(prunedLiterals ??= [])[literal] = (owner, property, literal, text.Trim());
				else if (node is ElementNode extension)
				{
					var isOnPlatform = IsOnPlatformExtension(extension, context);
					if ((!isOnPlatform && !IsOnIdiomExtension(extension, context))
						|| extension.Properties.TryGetValue("Converter", out _)
						|| parent is not ElementNode destination
						|| !extension.TryGetPropertyName(destination, out var destinationProperty))
						return;

					if (isOnPlatform)
					{
						if (SimplifyOnPlatformVisitor.GetOnPlatformExtensionValue(extension, platform) is { } selected)
							RememberExtensionLiteral(selected);
					}
					else
					{
						foreach (var value in GetExtensionValues(extension, isOnPlatform: false))
							RememberExtensionLiteral(value);
					}

					void RememberExtensionLiteral(INode value)
					{
						// Replace the object-typed extension slot with the actual destination.
						if (value is ValueNode { Value: string extensionText } extensionLiteral && IsRetiredLiteral(extensionText.Trim()))
							(prunedLiterals ??= [])[extensionLiteral] = (destination, destinationProperty, extension, extensionText.Trim());
					}
				}
			}, TreeVisitingMode.BottomUp), null);
			root.Accept(simplifier, null);
		}

		// Inferred OnIdiom<T> values are already checked by the normal property conversion.
		root.Accept(new InferOnIdiomTypeArgumentsVisitor(context), null);
		root.Accept(new XamlNodeVisitor((node, parent) =>
		{
			if (node is ValueNode literal)
				prunedLiterals?.Remove(literal);
			else if (node is ElementNode extension
				&& parent is ElementNode owner && node.TryGetPropertyName(owner, out var property)
				&& !extension.Properties.TryGetValue("Converter", out _))
			{
				var isOnPlatform = IsOnPlatformExtension(extension, context);
				if (!isOnPlatform && !IsOnIdiomExtension(extension, context))
					return;

				foreach (var value in GetExtensionValues(extension, isOnPlatform))
					ValidateExtensionValue(value, owner, property, extension, context);
			}
		}), null);

		if (prunedLiterals is not null)
		{
			foreach (var entry in prunedLiterals)
				Validate(entry.Key, entry.Value.Text, entry.Value.Owner, entry.Value.Property, entry.Value.PropertyValue, context);
		}
	}

	static IEnumerable<INode> GetExtensionValues(ElementNode extension, bool isOnPlatform)
	{
		foreach (var entry in extension.Properties)
		{
			var name = entry.Key.LocalName;
			if (isOnPlatform
				? name is "Default" or "Android" or "GTK" or "iOS" or "macOS" or "MacCatalyst" or "Tizen" or "WPF" or "WinUI"
				: InferOnIdiomTypeArgumentsVisitor.ValueProperties.Contains(name))
				yield return entry.Value;
		}

		foreach (var entry in extension.CollectionItems)
			yield return entry;
	}

	static bool IsOnPlatformExtension(ElementNode extension, SourceGenContext context)
		=> extension.XmlType.Name is "OnPlatform" or "OnPlatformExtension"
			&& IsExtension(extension, "Microsoft.Maui.Controls.Xaml.OnPlatformExtension", context);

	static bool IsOnIdiomExtension(ElementNode extension, SourceGenContext context)
		=> extension.XmlType.Name is "OnIdiom" or "OnIdiomExtension"
			&& IsExtension(extension, "Microsoft.Maui.Controls.Xaml.OnIdiomExtension", context);

	static bool IsExtension(ElementNode extension, string metadataName, SourceGenContext context)
		=> extension.XmlType.TryResolveTypeSymbol(null, context.Compilation, context.XmlnsCache, context.TypeCache, out var extensionType)
			&& SymbolEqualityComparer.Default.Equals(extensionType, context.Compilation.GetTypeByMetadataName(metadataName));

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
