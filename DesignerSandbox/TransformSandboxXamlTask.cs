using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;

namespace DesignerSandbox;

public class TransformSandboxXamlTask : Task
{
    [Required]
    public ITaskItem[] SandboxPages { get; set; } = Array.Empty<ITaskItem>();

    [Required]
    public string OutputDirectory { get; set; } = "";

    [Output]
    public ITaskItem[] GeneratedPages { get; set; } = Array.Empty<ITaskItem>();

    public override bool Execute()
    {
        if (SandboxPages.Length == 0)
        {
            GeneratedPages = Array.Empty<ITaskItem>();
            return true;
        }

        Directory.CreateDirectory(OutputDirectory);

        var results = new List<ITaskItem>(SandboxPages.Length);

        foreach (var page in SandboxPages)
        {
            var sourcePath = page.GetMetadata("FullPath");
            if (string.IsNullOrEmpty(sourcePath) || !File.Exists(sourcePath))
            {
                Log.LogError($"Sandbox XAML not found: {page.ItemSpec}");
                return false;
            }

            var link = page.GetMetadata("Link");
            var relativePath = !string.IsNullOrEmpty(link) ? link : page.ItemSpec;
            relativePath = relativePath.Replace('/', Path.DirectorySeparatorChar);

            var outputPath = Path.Combine(OutputDirectory, relativePath);
            var outputDir = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(outputDir))
                Directory.CreateDirectory(outputDir);

            try
            {
                var source = File.ReadAllText(sourcePath);
                var transformed = XamlSandboxTransformer.Transform(source);

                if (!File.Exists(outputPath) || File.ReadAllText(outputPath) != transformed)
                    File.WriteAllText(outputPath, transformed);
            }
            catch (Exception ex)
            {
                Log.LogError($"Failed to transform sandbox XAML '{sourcePath}': {ex.Message}");
                return false;
            }

            var generated = new TaskItem(outputPath);
            page.CopyMetadataTo(generated);
            generated.SetMetadata("Link", relativePath);
            generated.RemoveMetadata("Sandbox");
            results.Add(generated);

            Log.LogMessage(MessageImportance.Normal,
                $"DesignerSandbox: {sourcePath} -> {outputPath}");
        }

        GeneratedPages = results.ToArray();
        return !Log.HasLoggedErrors;
    }
}
