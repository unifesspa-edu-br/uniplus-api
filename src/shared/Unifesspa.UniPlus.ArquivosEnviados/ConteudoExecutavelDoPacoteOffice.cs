namespace Unifesspa.UniPlus.ArquivosEnviados;

internal static class ConteudoExecutavelDoPacoteOffice
{
    public static bool Contem(string nome)
    {
        string caminho = "/" + nome;
        if (nome.EndsWith("vbaProject.bin", StringComparison.OrdinalIgnoreCase)
            || caminho.Contains("/activeX/", StringComparison.OrdinalIgnoreCase)
            || caminho.Contains("/xl/macrosheets/", StringComparison.OrdinalIgnoreCase)
            || caminho.Contains("/xl/dialogsheets/", StringComparison.OrdinalIgnoreCase)) { return true; }

        return caminho.Contains("/embeddings/", StringComparison.OrdinalIgnoreCase)
            && (nome.EndsWith(".bin", StringComparison.OrdinalIgnoreCase)
                || nome.EndsWith(".docm", StringComparison.OrdinalIgnoreCase)
                || nome.EndsWith(".xlsm", StringComparison.OrdinalIgnoreCase)
                || nome.EndsWith(".pptm", StringComparison.OrdinalIgnoreCase));
    }
}
