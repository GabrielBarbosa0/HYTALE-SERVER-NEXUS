using System.Text.RegularExpressions;

namespace HytaleServerManager.Services;

public sealed record ServerLogDiagnostic(string Notice, string? ConsoleMessage = null);

public sealed class ServerLogDiagnostics
{
    private static readonly Regex FailedPluginPattern = new(
        @"Failed to setup plugin\s+(?<plugin>.+?)(?:\x1B\[[0-9;]*m|$)",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private readonly HashSet<string> _failedPlugins = new(StringComparer.OrdinalIgnoreCase);
    private bool _bootFailureReported;

    public void Reset()
    {
        _failedPlugins.Clear();
        _bootFailureReported = false;
    }

    public ServerLogDiagnostic? Analyze(string line)
    {
        var failedPlugin = FailedPluginPattern.Match(line);
        if (failedPlugin.Success)
        {
            var pluginName = failedPlugin.Groups["plugin"].Value.Trim();
            if (pluginName.Length > 0) _failedPlugins.Add(pluginName);
            return new ServerLogDiagnostic($"Mod incompatível detectado: {pluginName}");
        }

        if (line.Contains("Failed to boot HytaleServer", StringComparison.OrdinalIgnoreCase))
        {
            if (_bootFailureReported) return null;
            _bootFailureReported = true;

            if (_failedPlugins.Count > 0)
            {
                var plugins = string.Join(", ", _failedPlugins.OrderBy(name => name));
                return new ServerLogDiagnostic(
                    $"Servidor bloqueado por mod incompatível: {plugins}",
                    $"DIAGNÓSTICO: atualize ou desative o(s) mod(s) {plugins}. A Update 8 alterou APIs do servidor usadas por versões antigas de plugins.");
            }

            return new ServerLogDiagnostic(
                "O Hytale não conseguiu concluir a inicialização",
                "DIAGNÓSTICO: o servidor abortou o boot. Consulte as últimas exceções acima; depois de uma atualização do Hytale, atualize ou desative primeiro os mods citados no erro.");
        }

        if (line.Contains("Hytale Server Booted!", StringComparison.OrdinalIgnoreCase))
            return new ServerLogDiagnostic("Servidor Hytale pronto");

        if (line.Contains("Shutdown completed!", StringComparison.OrdinalIgnoreCase))
            return new ServerLogDiagnostic("Servidor encerrado com segurança");

        return null;
    }
}
