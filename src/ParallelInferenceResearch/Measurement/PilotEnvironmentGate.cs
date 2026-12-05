using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace ParallelInferenceResearch.Measurement;

/// <summary>
/// Mandatory AC power and Best Performance preconditions for WP3 duration estimation.
/// Hard-fails; does not warn-and-continue.
/// Best Performance on modern Windows is detected via PowerGetEffectiveOverlayScheme
/// (exact Best performance overlay GUID). A Balanced base plan or empty registry
/// ActiveOverlayAc alone must not cause a false negative when the effective overlay is Best performance.
/// </summary>
public static class PilotEnvironmentGate
{
    public sealed record EnvironmentSnapshot(
        bool AcPowerOnline,
        string AcStatusText,
        string ActiveSchemeGuid,
        string ActiveSchemeName,
        string? RegistryActiveOverlayAc,
        string? EffectiveOverlayGuid,
        uint EffectiveOverlayReturnCode,
        bool EffectiveOverlayApiSucceeded,
        bool BestPerformanceSatisfied,
        string BestPerformanceReason,
        string MachineName,
        string OsDescription,
        string ProcessorCount,
        string DotnetRuntime);

    public static EnvironmentSnapshot CaptureAndRequire()
    {
        var snapshot = Capture();
        if (!snapshot.AcPowerOnline)
        {
            throw new InvalidOperationException(
                "WP3 hard-fail: AC power is not connected. " +
                $"Detected AC status: {snapshot.AcStatusText}. Do not continue with a warning.");
        }

        if (!snapshot.BestPerformanceSatisfied)
        {
            throw new InvalidOperationException(
                "WP3 hard-fail: Windows power mode is not Best Performance. " +
                $"Reason: {snapshot.BestPerformanceReason} " +
                $"Active scheme: '{snapshot.ActiveSchemeName}' ({snapshot.ActiveSchemeGuid}); " +
                $"EffectiveOverlay: '{snapshot.EffectiveOverlayGuid ?? "(none)"}' " +
                $"(apiSucceeded={snapshot.EffectiveOverlayApiSucceeded}, code={snapshot.EffectiveOverlayReturnCode}); " +
                $"Registry ActiveOverlayAc: '{snapshot.RegistryActiveOverlayAc ?? "(none)"}'. " +
                "Do not continue with a warning.");
        }

        return snapshot;
    }

    public static EnvironmentSnapshot Capture() =>
        Capture(QueryEffectiveOverlayScheme, ReadAcLineStatus, ReadActivePowerScheme, ReadRegistryActiveOverlayAc);

    /// <summary>Test seam: inject overlay/AC/scheme readers.</summary>
    internal static EnvironmentSnapshot Capture(
        Func<PowerModeSatisfaction.EffectiveOverlayQuery> queryEffectiveOverlay,
        Func<(bool Online, string Text)> readAc,
        Func<(string Guid, string Name)> readScheme,
        Func<string?> readRegistryOverlay)
    {
        var (acOnline, acText) = readAc();
        var (schemeGuid, schemeName) = readScheme();
        var registryOverlay = readRegistryOverlay();
        var effective = queryEffectiveOverlay();
        var evaluation = PowerModeSatisfaction.Evaluate(effective, schemeGuid);

        return new EnvironmentSnapshot(
            AcPowerOnline: acOnline,
            AcStatusText: acText,
            ActiveSchemeGuid: schemeGuid,
            ActiveSchemeName: schemeName,
            RegistryActiveOverlayAc: registryOverlay,
            EffectiveOverlayGuid: effective.ApiSucceeded ? effective.OverlayGuid.ToString() : null,
            EffectiveOverlayReturnCode: effective.ReturnCode,
            EffectiveOverlayApiSucceeded: effective.ApiSucceeded,
            BestPerformanceSatisfied: evaluation.Satisfied,
            BestPerformanceReason: evaluation.Reason,
            MachineName: Environment.MachineName,
            OsDescription: RuntimeInformation.OSDescription,
            ProcessorCount: Environment.ProcessorCount.ToString(),
            DotnetRuntime: Environment.Version.ToString());
    }

    internal static PowerModeSatisfaction.EffectiveOverlayQuery QueryEffectiveOverlayScheme()
    {
        if (!OperatingSystem.IsWindows())
        {
            return new PowerModeSatisfaction.EffectiveOverlayQuery(
                ApiSucceeded: false,
                ReturnCode: 0x80070001, // rough "not supported"
                OverlayGuid: Guid.Empty);
        }

        var code = PowerGetEffectiveOverlayScheme(out var overlay);
        return new PowerModeSatisfaction.EffectiveOverlayQuery(
            ApiSucceeded: code == 0,
            ReturnCode: code,
            OverlayGuid: overlay);
    }

    private static (bool Online, string Text) ReadAcLineStatus()
    {
        if (!GetSystemPowerStatus(out var status))
        {
            return (false, "GetSystemPowerStatus failed");
        }

        return status.ACLineStatus switch
        {
            0 => (false, "Offline (on battery)"),
            1 => (true, "Online (AC)"),
            255 => (false, "Unknown"),
            _ => (false, $"Unexpected ACLineStatus={status.ACLineStatus}")
        };
    }

    private static (string Guid, string Name) ReadActivePowerScheme()
    {
        var psi = new ProcessStartInfo
        {
            FileName = "powercfg",
            Arguments = "/getactivescheme",
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        using var proc = Process.Start(psi)
                         ?? throw new InvalidOperationException("Failed to start powercfg.");
        var output = proc.StandardOutput.ReadToEnd();
        proc.WaitForExit(10_000);
        var match = Regex.Match(
            output,
            @"GUID:\s*([0-9a-fA-F\-]+)\s*\(([^)]*)\)",
            RegexOptions.CultureInvariant);
        if (!match.Success)
        {
            return ("(unparsed)", output.Trim());
        }

        return (match.Groups[1].Value.Trim(), match.Groups[2].Value.Trim());
    }

    /// <summary>
    /// Registry ActiveOverlayAc is diagnostic only. An empty value must not by itself fail the gate
    /// when PowerGetEffectiveOverlayScheme reports Best performance.
    /// </summary>
    private static string? ReadRegistryActiveOverlayAc()
    {
        if (!OperatingSystem.IsWindows())
        {
            return null;
        }

        try
        {
            using var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(
                @"SYSTEM\CurrentControlSet\Control\Power\User\PowerSchemes");
            var value = key?.GetValue("ActiveOverlayAc");
            return value?.ToString();
        }
        catch
        {
            return null;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SystemPowerStatus
    {
        public byte ACLineStatus;
        public byte BatteryFlag;
        public byte BatteryLifePercent;
        public byte SystemStatusFlag;
        public int BatteryLifeTime;
        public int BatteryFullLifeTime;
    }

    [DllImport("kernel32.dll")]
    private static extern bool GetSystemPowerStatus(out SystemPowerStatus lpSystemPowerStatus);

    /// <summary>
    /// Returns the effective power overlay scheme (Windows Settings power mode).
    /// ERROR_SUCCESS (0) on success.
    /// </summary>
    [DllImport("powrprof.dll")]
    private static extern uint PowerGetEffectiveOverlayScheme(out Guid EffectiveOverlayScheme);
}
