using System;
using System.IO;
using Robust.Shared.ContentPack;
using Robust.Shared.IoC;
using Robust.Shared.Utility;

namespace Content.Tests;

/// <summary>
/// Gives client tests the repository's fonts, interface textures and shaders. RobustUnitTest has no resources of its own.
/// </summary>
internal static class ClientResources {
    public static void Mount() {
        var repository = new DirectoryInfo(AppContext.BaseDirectory);
        while (!Directory.Exists(Path.Combine(repository.FullName, "Resources", "Fonts")))
            repository = repository.Parent ?? throw new DirectoryNotFoundException("The repository's resources");

        var resources = new MemoryContentRoot();
        Add(resources, Path.Combine(repository.FullName, "Resources"), "Fonts");
        Add(resources, Path.Combine(repository.FullName, "Resources"), "Textures/Interface");
        Add(resources, Path.Combine(repository.FullName, "RobustToolbox", "Resources"), "EngineFonts/NotoSans");
        Add(resources, Path.Combine(repository.FullName, "RobustToolbox", "Resources"), "Shaders");
        IoCManager.Resolve<IResourceManager>().AddRoot(ResPath.Root, resources);
    }

    private static void Add(MemoryContentRoot resources, string root, string directory) {
        foreach (var file in Directory.EnumerateFiles(Path.Combine(root, directory), "*", SearchOption.AllDirectories)) {
            var path = Path.GetRelativePath(root, file).Replace('\\', '/');
            resources.AddOrUpdateFile(new ResPath(path), File.ReadAllBytes(file));
        }
    }
}
