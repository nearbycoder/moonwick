using System.Collections.Generic;
using UnityEditor.Build;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace MW.EditorTools
{
    /// Building for Windows from a Mac: the native 16-bit variants of URP's STP upscaler need Microsoft's DXC compiler,
    /// which Unity only runs for Direct3D in the Windows editor. Those variants fail with "can only use DXC to target D3D
    /// from the Windows Editor", so a Mac-built player never has them either way (Direct3D 11 has no native 16-bit maths
    /// to use them on). Leaving them out changes nothing in the player, keeps the 32-bit variants, and keeps the build log
    /// free of 64 errors. A Windows editor still builds them.
    class StripDxc : IPreprocessComputeShaders
    {
        public int callbackOrder => 0;

        public void OnProcessComputeShader(ComputeShader shader, string kernelName, IList<ShaderCompilerData> data)
        {
            if (Application.platform == RuntimePlatform.WindowsEditor) return;
            var half = new ShaderKeyword(shader, "UNITY_DEVICE_SUPPORTS_NATIVE_16BIT");
            if (!half.IsValid()) return;
            for (int i = data.Count - 1; i >= 0; i--)
                if (data[i].shaderCompilerPlatform == ShaderCompilerPlatform.D3D && data[i].shaderKeywordSet.IsEnabled(half))
                    data.RemoveAt(i);
        }
    }
}
