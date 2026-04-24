using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace DesignerSandbox;

internal static class XamlSandboxTransformer
{
    private static readonly XNamespace PresentationNs = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace XamlNs = "http://schemas.microsoft.com/winfx/2006/xaml";
    private static readonly XNamespace McNs = "http://schemas.openxmlformats.org/markup-compatibility/2006";
    private static readonly XNamespace BlendNs = "http://schemas.microsoft.com/expression/blend/2008";

    private static readonly HashSet<string> DesignOnlyNamespaces = new(StringComparer.Ordinal)
    {
        McNs.NamespaceName,
        BlendNs.NamespaceName,
    };

    public static string Transform(string sandboxXaml)
    {
        if (string.IsNullOrWhiteSpace(sandboxXaml))
            throw new InvalidOperationException("Sandbox XAML is empty.");

        var doc = XDocument.Parse(sandboxXaml, LoadOptions.PreserveWhitespace);
        var root = doc.Root
                   ?? throw new InvalidOperationException("Sandbox XAML has no root element.");

        var resources = FindResourcesElement(root);

        var output = new XElement(PresentationNs + "ResourceDictionary");
        CopyNamespaceDeclarations(root, output);

        if (resources != null)
            CopyResourceChildren(resources, output);

        var settings = new XmlWriterSettings
        {
            Indent = true,
            IndentChars = "    ",
            OmitXmlDeclaration = true,
            Encoding = new UTF8Encoding(false),
            NewLineHandling = NewLineHandling.Replace,
        };

        using var ms = new MemoryStream();
        using (var writer = XmlWriter.Create(ms, settings))
        {
            new XDocument(output).Save(writer);
        }
        return Encoding.UTF8.GetString(ms.ToArray());
    }

    private static XElement? FindResourcesElement(XElement root)
    {
        var expectedLocalName = root.Name.LocalName + ".Resources";
        return root.Elements()
            .FirstOrDefault(e =>
                e.Name.Namespace == root.Name.Namespace &&
                e.Name.LocalName == expectedLocalName);
    }

    private static void CopyNamespaceDeclarations(XElement source, XElement target)
    {
        foreach (var attr in source.Attributes())
        {
            if (!attr.IsNamespaceDeclaration) continue;
            if (DesignOnlyNamespaces.Contains(attr.Value)) continue;

            if (attr.Name.LocalName == "xmlns")
            {
                if (attr.Value == PresentationNs.NamespaceName) continue;
                target.Add(new XAttribute("xmlns", attr.Value));
            }
            else
            {
                target.Add(new XAttribute(attr.Name, attr.Value));
            }
        }
    }

    private static void CopyResourceChildren(XElement resources, XElement target)
    {
        foreach (var child in resources.Elements())
        {
            if (child.Name == PresentationNs + "ResourceDictionary")
            {
                foreach (var grandchild in child.Elements())
                    target.Add(StripDesignOnly(new XElement(grandchild)));
            }
            else
            {
                target.Add(StripDesignOnly(new XElement(child)));
            }
        }
    }

    private static XElement StripDesignOnly(XElement element)
    {
        var toRemove = element.Attributes()
            .Where(a =>
                a.Name.Namespace == BlendNs ||
                a.Name == McNs + "Ignorable")
            .ToList();
        foreach (var a in toRemove)
            a.Remove();

        foreach (var descendant in element.Descendants().ToList())
        {
            var descAttrsToRemove = descendant.Attributes()
                .Where(a =>
                    a.Name.Namespace == BlendNs ||
                    a.Name == McNs + "Ignorable")
                .ToList();
            foreach (var a in descAttrsToRemove)
                a.Remove();
        }

        return element;
    }
}
