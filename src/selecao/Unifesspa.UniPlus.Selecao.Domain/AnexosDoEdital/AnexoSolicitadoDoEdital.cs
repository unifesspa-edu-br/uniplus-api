namespace Unifesspa.UniPlus.Selecao.Domain.AnexosDoEdital;

/// <summary>
/// Um anexo que o administrador pede para o edital: o documento a publicar e o nome
/// com que o arquivo é baixado.
/// </summary>
/// <param name="DocumentoId">O documento a publicar do mesmo processo.</param>
/// <param name="Nome">Nome do arquivo no download; a extensão do formato é acrescentada quando falta.</param>
public sealed record AnexoSolicitadoDoEdital(Guid? DocumentoId, string? Nome);

/// <summary>Caminhos dos campos da lista de anexos do edital.</summary>
public static class CamposDosAnexosDoEdital
{
    public const string Anexos = "anexos";
    public static string DocumentoId(int posicao) => $"{Anexos}[{posicao}].documentoId";
    public static string Nome(int posicao) => $"{Anexos}[{posicao}].nome";
}
