using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Runtime.Loader;
using System.Security.Cryptography;
using System.Threading;
using Dalamud.Plugin;

namespace DDuck.PublicShell;

internal sealed class ModuleLoader : IDisposable
{
    private ModuleContext? context;
    private IModule? module;
    public IModule? Module => Volatile.Read(ref module);
    public bool Failed { get; private set; }
    public Version? OutdatedVersion { get; private set; }

    // The CN API 15 host adds this language to Dalamud's enum.
    internal static bool IsChineseRuntime => typeof(IDalamudPluginInterface).Assembly
        .GetType("Dalamud.Game.ClientLanguage")?.GetEnumNames().Contains("ChineseSimplified", StringComparer.Ordinal) == true;

    public void Load(IDalamudPluginInterface pluginInterface)
    {
        Dispose();
        Failed = false;
        OutdatedVersion = null;
        var stage = "locating access file";
        try
        {
#if LOCAL_DEV_BUILD
            stage = "initializing local development module";
            InitializeModule(new global::DDuck.Plugin(), pluginInterface);
#else
            var folder = Path.Combine(pluginInterface.GetPluginConfigDirectory(), "tasks");
            var path = Path.Combine(folder, "DDuck.Access.dll");
            if (!File.Exists(path))
            {
                Plugin.Log?.Information("[Access] No access file is installed.");
                return;
            }
            stage = "checking access path";
            for (var item = new FileInfo(path) as FileSystemInfo; item != null;
                 item = item is FileInfo file ? file.Directory : ((DirectoryInfo)item).Parent)
                if ((item.Attributes & FileAttributes.ReparsePoint) != 0)
                    throw new InvalidDataException("Invalid access location.");
            // A single bounded, non-shared read prevents a path swap between verification and execution.
            byte[] bytes;
            stage = "reading access file";
            using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                if (file.Length > ModulePackage.MaximumBytes) throw new InvalidDataException("Access package is too large.");
                bytes = new byte[checked((int)file.Length)];
                file.ReadExactly(bytes);
            }
            stage = "validating and decrypting access package";
            var privateJsonPath = Path.Combine(folder, "DDuck.json");
            XA.Access.PrivateManifest.Validate(bytes, File.Exists(privateJsonPath) ? XA.Access.PrivateManifest.ReadFile(privateJsonPath) : null, "DDuck");
            var hostVersion = Version.Parse(BuildInfo.Version);
            var plaintext = ModulePackage.VerifyAndDecrypt(bytes, TrustAnchor.PublicKey, hostVersion);
            try
            {
                stage = "checking private access version";
                using (var carrier = new PEReader(new MemoryStream(bytes, false)))
                {
                    var installed = carrier.GetMetadataReader().GetAssemblyDefinition().Version;
                    if (installed < hostVersion)
                    {
                        OutdatedVersion = installed;
                        throw new InvalidDataException($"Private access {installed} requires an update to {hostVersion} or later.");
                    }
                }
                stage = "loading access assembly";
                context = new ModuleContext();
                using var stream = new MemoryStream(plaintext, false);
                var assembly = context.LoadAccessAssembly(stream);
                stage = "resolving access entry point and dependencies";
                var entries = assembly.GetTypes().Where(t => !t.IsAbstract && typeof(IModule).IsAssignableFrom(t)).ToArray();
                if (entries.Length != 1) throw new InvalidDataException("Invalid access entry point.");
                stage = "constructing access module";
                var candidate = (IModule?)Activator.CreateInstance(entries[0]) ?? throw new InvalidDataException("Access initialization failed.");
                stage = "initializing access module";
                InitializeModule(candidate, pluginInterface);
                Plugin.Log?.Information("[Access] Private module initialized successfully (host {Version}).", BuildInfo.Version);
            }
            finally { CryptographicOperations.ZeroMemory(plaintext); }
#endif
        }
        catch (Exception error)
        {
            ReportFailure(stage, error);
            Dispose();
            Failed = true;
        }
    }

    internal void InitializeModule(IModule candidate, IDalamudPluginInterface pluginInterface)
    {
        try
        {
            candidate.Initialize(pluginInterface, BuildInfo.Version);
            // Draw/command callbacks must never observe a partially initialized instance.
            Volatile.Write(ref module, candidate);
        }
        catch
        {
            try { candidate.Dispose(); }
            catch (Exception error) { ReportFailure("disposing incomplete access module", error); }
            throw;
        }
    }

    private static void ReportFailure(string stage, Exception error)
    {
        try
        {
            Plugin.Log?.Error(error, "[Access] Failed while {Stage} (host {Version}).", stage, BuildInfo.Version);
            if (error is ReflectionTypeLoadException types)
                foreach (var loaderError in types.LoaderExceptions)
                    if (loaderError != null) Plugin.Log?.Error(loaderError, "[Access] Entry-point dependency load failed.");
        }
        catch { /* Logging must not interrupt candidate disposal or context unloading. */ }
    }

    public void Dispose()
    {
        var previous = Interlocked.Exchange(ref module, null);
        try { previous?.Dispose(); }
        catch (Exception error) { Failed = true; ReportFailure("disposing access module", error); }
        finally
        {
            try { context?.Unload(); }
            catch (Exception error) { Failed = true; ReportFailure("unloading access context", error); }
            finally { context = null; }
        }
    }

    private sealed class ModuleContext : AssemblyLoadContext
    {
        private Assembly? accessAssembly;
        public ModuleContext() : base("DDuck.Access." + Guid.NewGuid().ToString("N"), true) { }
        public Assembly LoadAccessAssembly(Stream stream)
        {
            // The caller has authenticated and decrypted these bytes before creating this context.
            accessAssembly = LoadFromStream(stream);
            return accessAssembly;
        }
        protected override Assembly? Load(AssemblyName name)
        {
            var contract = typeof(IModule).Assembly;
            if (name.Name == contract.GetName().Name)
                return name.FullName == contract.GetName().FullName ? contract : throw new FileLoadException("Access contract mismatch.");
            var ui = typeof(AethertekUI.MaterialTheme).Assembly;
            if (name.Name == ui.GetName().Name)
                return name.FullName == ui.GetName().FullName ? ui : throw new FileLoadException("Access UI dependency mismatch.");
            var uiAdapter = typeof(AethertekUI.Dalamud.MaterialWindowMotion).Assembly;
            if (name.Name == uiAdapter.GetName().Name)
                return name.FullName == uiAdapter.GetName().FullName ? uiAdapter : throw new FileLoadException("Access UI adapter identity mismatch.");
            var chineseLumina = name.Name == "Lumina" && IsChineseRuntime;
            if (name.Name is "FFXIVClientStructs" or "Dalamud" || chineseLumina)
            {
                // Share the running host's framework assemblies across compatible patch updates.
                var hostAssembly = typeof(IDalamudPluginInterface).Assembly;
                var hostContext = AssemblyLoadContext.GetLoadContext(hostAssembly)
                    ?? throw new FileLoadException("Dalamud host load context is unavailable.");
                var hostRequest = (AssemblyName)name.Clone();
                hostRequest.Version = null;
                var dependency = hostContext.LoadFromAssemblyName(hostRequest);
                var identity = dependency.GetName();
                hostRequest.Version = identity.Version;
                var compatibleVersion = chineseLumina
                    // CN Dalamud's Lumina is unversioned. Permit the observed
                    // API 15 pairing only, from the actual host context below.
                    ? identity.Version == name.Version || name.Version == new Version(7, 0, 0, 0) && identity.Version == new Version(0, 0, 0, 0)
                    : name.Version == null || identity.Version != null && identity.Version >= name.Version;
                if (hostRequest.FullName != identity.FullName ||
                    AssemblyLoadContext.GetLoadContext(dependency) != hostContext ||
                    !compatibleVersion ||
                    !string.Equals(Path.GetDirectoryName(dependency.Location),
                        Path.GetDirectoryName(hostAssembly.Location), StringComparison.OrdinalIgnoreCase))
                    throw new FileLoadException($"Requested Access dependency {name.FullName} does not match the running Dalamud host assembly {identity.FullName}.");
                return dependency;
            }
            var runtime = Path.GetDirectoryName(typeof(object).Assembly.Location)!;
            var dalamud = Path.GetDirectoryName(typeof(IDalamudPluginInterface).Assembly.Location)!;
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (assembly.IsDynamic || assembly.GetName().FullName != name.FullName) continue;
                var directory = Path.GetDirectoryName(assembly.Location);
                if (string.Equals(directory, runtime, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(directory, dalamud, StringComparison.OrdinalIgnoreCase)) return assembly;
            }
            if (string.IsNullOrEmpty(name.Name) || name.Name.IndexOfAny(new[] { '/', '\\', ':' }) >= 0)
                throw new FileLoadException("Invalid access dependency.");
            foreach (var directory in new[] { runtime, dalamud })
            {
                var path = Path.Combine(directory, name.Name + ".dll");
                if (!File.Exists(path) || AssemblyName.GetAssemblyName(path).FullName != name.FullName) continue;
                return AssemblyLoadContext.Default.LoadFromAssemblyPath(path);
            }
            throw new FileNotFoundException("Unsupported access dependency: " + name.FullName);
        }
    }
}
