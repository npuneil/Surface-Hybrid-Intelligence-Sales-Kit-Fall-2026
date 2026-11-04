using System.Reflection;
using Dk = SurfaceDeviceKit;

namespace SalesKit.Core;

/// <summary>A note for the Your Surface page when this copy of the kit is not the package made for this PC.</summary>
internal sealed record PackageNote(bool Warning, string Title, string Message);

/// <summary>
/// The kit ships as one package per silicon family: Snapdragon (Arm64), Intel (x64, also for AMD), and NVIDIA on Arm64 (Surface Laptop Ultra)
/// or x64 (Surface Laptop Studio and Surface Book). The Arm64 packages hold the same app; the family decides the test script's expectations
/// and the notes it shows. The family is stamped at build time (KitSilicon) and is "any" for a developer build. Which package a PC takes
/// comes from the device kit (<see cref="Dk.SiliconPackage"/>), so every demo built on the kit agrees.
/// </summary>
internal static class KitPackage
{
    /// <summary>"Snapdragon", "Intel", "NVIDIA", or "any" for a developer build.</summary>
    internal static string Silicon { get; } =
        Dk.SiliconPackage.Family(typeof(KitPackage).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == "KitSilicon")?.Value) ?? "any";

    internal static string Architecture => RuntimeInformation.ProcessArchitecture == System.Runtime.InteropServices.Architecture.Arm64 ? "arm64" : "x64";

    /// <summary>For example "Snapdragon-arm64"; "dev-arm64" for a build without a family.</summary>
    internal static string Name => Dk.SiliconPackage.Name(Silicon, Architecture);

    /// <summary>The package made for this PC.</summary>
    internal static string Recommended(HardwareInfo hw) => Dk.SiliconPackage.For(hw.Profile);

    internal static string Describe(string package) => Dk.SiliconPackage.Describe(package);

    /// <summary>Null when this copy is the right package (or a developer build on matching hardware).</summary>
    internal static PackageNote? Mismatch(HardwareInfo hw)
    {
        if (hw.IsSimulated) return null;
        string want = Recommended(hw);
        if (hw.IsEmulated)
            return new PackageNote(true, "Use the Arm64 package",
                $"This is the {Name} copy of the kit, running under x64 emulation on this Arm64 Surface, so local AI can use only the CPU. " +
                $"Open the {Describe(want)} package to run local AI on {(want == Dk.SiliconPackage.NvidiaArm64 ? "the NVIDIA GPU" : "the NPU or GPU")}.");
        if (Silicon == "any" || Name == want) return null;
        return new PackageNote(false, "Another package fits this PC better",
            $"This is the {Describe(Name)} package. The demos work, but this PC matches the {Describe(want)} package, and that package's test " +
            "script checks the results this PC should give.");
    }
}
