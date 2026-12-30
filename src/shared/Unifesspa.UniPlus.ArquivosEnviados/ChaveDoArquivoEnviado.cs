namespace Unifesspa.UniPlus.ArquivosEnviados;

public static class ChaveDoArquivoEnviado
{
    /// <summary>
    /// Inclui a chave prevista após o envio, pois o verificador ainda pode gravar a cópia definitiva.
    /// </summary>
    public static string? ObterChaveDefinitivaARemover(this IArquivoEnviado arquivo)
    {
        ArgumentNullException.ThrowIfNull(arquivo);
        return arquivo.ObjectKeyConfirmado ?? (arquivo.ETag is null ? null : arquivo.ChaveDefinitivaPrevista);
    }
}
