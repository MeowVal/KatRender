namespace KatRender.Core;

public static class AssetManager
{
    private const string AssetRoot = "Assets";

    private static readonly Dictionary<string, byte[]> Cache = new();

    public static byte[] LoadBytes(string path)
    {
        if (Cache.TryGetValue(path, out var bytes))
            return bytes;

        bytes = File.ReadAllBytes(
            Path.Combine(AssetRoot, path));

        Cache[path] = bytes;

        return bytes;
    }

    public static void Unload(string path)
    {
        Cache.Remove(path);
    }
    
    public static void Clear()
    {
        Cache.Clear();
    }

    public static string LoadText(string path)
    {
        return File.ReadAllText(GetPath(path));
    }

    private static string GetPath(string path)
    {
        return Path.Combine(AssetRoot, path);
    }
}