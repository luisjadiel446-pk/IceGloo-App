using System.Text;
using System.Text.Json;

namespace IceGloo;

/// <summary>Enlaces que abren una IA con el conector de IceGloo ya escrito.</summary>
public static class Enlaces
{
    public static readonly string Claude = "https://claude.ai/customize/connectors?modal=add-custom-connector&connectorName=IceGloo&connectorUrl=" + Uri.EscapeDataString(Servidor.Conector);
    public static readonly string Cursor = "cursor://anysphere.cursor-deeplink/mcp/install?name=icegloo&config=" + Uri.EscapeDataString(Convert.ToBase64String(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { url = Servidor.Conector }))));
    public static readonly string VsCode = "vscode:mcp/install?" + Uri.EscapeDataString(JsonSerializer.Serialize(new { name = "icegloo", type = "http", url = Servidor.Conector }));
}
