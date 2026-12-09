using Brutal.SlangApi;
using Brutal.Strings;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using KatRender.Core;

namespace KatRender.Graphics.Shaders;

public abstract class SlangShaderCompiler
{
    private static readonly IGlobalSession Session =
        Slang.CreateGlobalSession();

    private static readonly String8[] SearchPaths =
    [
        "Assets/Shaders"u8,
        "Assets/Shaders/Include"u8,
    ];

    // Shaders: positions and colours come from the vertex buffer.
    public static VkShaderModule Compile(DeviceEx device, ReadOnlySpan<byte> path, ReadOnlySpan<byte> entryPoint, Stage stage)
    {
        using var request = Session.CreateCompileRequest();

        request.SetCodeGenTarget(CompileTarget.Spirv);

        foreach (var searchPath in SearchPaths) request.AddSearchPath(searchPath);

        var translationUnit = request.AddTranslationUnit(SourceLanguage.Slang, path);

        request.AddTranslationUnitSourceString(translationUnit, path, AssetManager.LoadBytes(Utf8.GetString(path)));

        var ep = request.AddEntryPoint(translationUnit, entryPoint, stage);

        var result = request.Compile();

        if (result.IsFailure)
        {
            throw new Exception(request.GetDiagnosticOutput());
        }

        unsafe
        {
            var spirv = request.GetEntryPointCode(ep, out var size);

            return ShaderModuleExtensions.FromSpirv(device, new ReadOnlySpan<byte>(spirv, (int)size), null);
        }
    }
}