namespace Unifesspa.UniPlus.Portal.API.Controllers;

using System.ComponentModel;
using System.Text.Json.Serialization;

using Unifesspa.UniPlus.Portal.Application.Certames;

/// <summary>
/// A página pública do certame: os dados publicados por Seleção e a linha do tempo de atos de
/// Publicações, prontos para a tela do Portal do Candidato.
/// </summary>
/// <param name="Identificador">Identificador legível do certame, o mesmo do endereço da página.</param>
/// <param name="Nome">Título do certame congelado na publicação.</param>
/// <param name="NumeroEdital">Número do edital como declarado na publicação, quando declarado.</param>
/// <param name="Situacao">
/// Situação da janela de inscrição no instante da leitura, com o vocabulário da vitrine.
/// </param>
/// <param name="DocumentoEditalUrl">
/// Endereço público do edital vigente no acervo. Seleção só divulga o certame depois de copiar o
/// edital, então a ausência quer dizer versão sem documento publicado, nunca erro. O documento não
/// trafega pela Portal.
/// </param>
/// <param name="DataDoAto">
/// Data que o documento do edital vigente declara, a do ato que criou a versão servida. Ausente quando a
/// linha do tempo não alcança esse ato.
/// </param>
/// <param name="LinhaDoTempo">Atos do certame, do mais recente para o mais antigo.</param>
/// <param name="Aviso">
/// Texto neutro presente quando a linha do tempo está temporariamente vazia ou incompleta; ausente
/// quando ela está completa.
/// </param>
internal sealed record CertamePublicoResponse(
    string Identificador,
    string Nome,
    string? NumeroEdital,
    SituacaoDaInscricao Situacao,
    Uri? DocumentoEditalUrl,
    DateOnly? DataDoAto,
    IReadOnlyList<EventoDaLinhaDoTempoResponse> LinhaDoTempo,
    string? Aviso)
{
    /// <summary>
    /// Texto do aviso de linha do tempo degradada. Um só texto para todos os motivos: a página não
    /// explica ao público o estado interno das origens.
    /// </summary>
    internal const string AvisoDeLinhaDoTempoIncompleta =
        "A lista de publicações deste processo seletivo pode estar incompleta no momento. "
        + "Tente novamente em alguns minutos.";

    internal static CertamePublicoResponse De(string identificador, PaginaDoCertame pagina) =>
        new(
            identificador,
            pagina.Nome,
            pagina.NumeroEdital,
            pagina.Situacao,
            pagina.DocumentoEditalUrl,
            pagina.DataDoAto,
            [.. pagina.LinhaDoTempo.Select(EventoDaLinhaDoTempoResponse.De)],
            pagina.Degradacao is null ? null : AvisoDeLinhaDoTempoIncompleta);
}

/// <summary>
/// Um ato na linha do tempo da página pública.
/// </summary>
/// <param name="Id">Identificador do ato.</param>
/// <param name="Data">Data declarada no documento do ato.</param>
/// <param name="Titulo">Nome do tipo do ato seguido do número, quando declarado, sem compor o ano.</param>
/// <param name="Numero">Número do ato como declarado pelo órgão. Ausente quando o ato não declara número.</param>
/// <param name="Ano">Ano da numeração declarada pelo órgão (não é o ano da data do ato).</param>
/// <param name="Tipo">Tipo do ato.</param>
/// <param name="Descricao">Motivo da retificação, quando o ato retifica outro.</param>
/// <param name="DocumentoUrl">
/// Endereço público do documento principal do ato no acervo. Ausente quando o acervo não tem o
/// documento do ato — hoje só o ato que criou a versão vigente o tem. Repete o endereço do documento
/// de papel <c>principal</c> em <paramref name="Documentos"/> e fica para quem ainda não lê a lista.
/// </param>
/// <param name="Documentos">
/// Os documentos do ato no acervo, o principal primeiro e os anexos em seguida, na ordem em que o
/// ato os apresenta. Lista vazia quando o acervo não tem documento do ato.
/// </param>
internal sealed record EventoDaLinhaDoTempoResponse(
    Guid Id,
    DateOnly Data,
    string Titulo,
    string? Numero,
    int Ano,
    TipoDoEventoResponse Tipo,
    string? Descricao,
    Uri? DocumentoUrl,
    IReadOnlyList<DocumentoDoEventoResponse> Documentos)
{
    internal static EventoDaLinhaDoTempoResponse De(EventoDaLinhaDoTempo evento) =>
        new(
            evento.Id,
            evento.Data,
            evento.Titulo,
            evento.Numero,
            evento.Ano,
            new TipoDoEventoResponse(evento.Tipo.Codigo, evento.Tipo.Nome),
            evento.Descricao,
            evento.DocumentoUrl,
            [.. evento.Documentos.Select(DocumentoDoEventoResponse.De)])
        {
            CorrigidaPor = evento.CorrigidaPor is { } correcao ? CorrecaoDoEventoResponse.De(correcao) : null,
            SubstituidaPor = evento.SubstituidaPor is { } substituicao ? SubstituicaoDoEventoResponse.De(substituicao) : null,
            Papel = ConverterPapel(evento.Papel),
        };

    private static PapelDaPublicacaoResponse? ConverterPapel(PapelDaPublicacao? papel)
    {
        return papel is null ? null : new(papel.Codigo, papel.Rotulo);
    }

    [Description("Papel do resultado, ou nulo quando a publicação não possui papel.")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public required PapelDaPublicacaoResponse? Papel { get; init; }

    [Description("Ato que corrigiu esta publicação, quando houver.")]
    public CorrecaoDoEventoResponse? CorrigidaPor { get; init; }

    [Description("Ato que substituiu esta publicação ao publicá-la novamente em novo ciclo; nunca indica errata.")]
    public SubstituicaoDoEventoResponse? SubstituidaPor { get; init; }
}

/// <summary>Código e rótulo do papel da publicação de resultado.</summary>
internal sealed record PapelDaPublicacaoResponse(string Codigo, string Rotulo);


/// <summary>
/// Um documento de um ato no acervo público: o edital ou um anexo dele.
/// </summary>
/// <param name="Papel"><c>principal</c> para o documento que é o próprio ato, <c>anexo</c> para o que o acompanha.</param>
/// <param name="Nome">Nome com que o arquivo é salvo por quem o baixa.</param>
/// <param name="TipoDeMidia">Tipo de mídia do arquivo.</param>
/// <param name="TamanhoBytes">Tamanho do arquivo, em bytes.</param>
/// <param name="Url">Endereço público do arquivo no acervo. O documento não trafega pela Portal.</param>
internal sealed record DocumentoDoEventoResponse(
    PapelDoDocumento Papel,
    string Nome,
    string TipoDeMidia,
    long TamanhoBytes,
    Uri Url)
{
    internal static DocumentoDoEventoResponse De(DocumentoDoEvento documento) =>
        new(documento.Papel, documento.Nome, documento.TipoDeMidia, documento.TamanhoBytes, documento.Url);
}

/// <summary>
/// Tipo de um ato da linha do tempo.
/// </summary>
/// <param name="Codigo">Código do tipo do ato.</param>
/// <param name="Nome">Nome do tipo copiado no registro do ato, ou o código quando o ato não o tem.</param>
internal sealed record TipoDoEventoResponse(string Codigo, string Nome);

internal sealed record CorrecaoDoEventoResponse(
    [property: Description("Identificador do ato que corrigiu a publicação; ele pode não estar na linha do tempo.")] Guid AtoId,
    [property: Description("Título do ato que corrigiu a publicação.")] string Titulo,
    [property: Description("Retificação quando a correção criou nova versão da configuração; errata nos demais casos.")] NaturezaDaCorrecaoDoEvento Natureza,
    [property: Description("Endereço do documento principal; nulo enquanto a cópia ao acervo não terminou ou o ato não foi divulgado.")] Uri? DocumentoUrl)
{
    internal static CorrecaoDoEventoResponse De(CorrecaoDoEvento correcao) =>
        new(correcao.AtoId, correcao.Titulo, correcao.Natureza, correcao.DocumentoUrl);
}

internal sealed record SubstituicaoDoEventoResponse(
    [property: Description("Identificador do ato que substituiu a publicação; ele pode não estar na linha do tempo.")] Guid AtoId,
    [property: Description("Título do ato que substituiu a publicação.")] string Titulo,
    [property: Description("Data declarada no ato que substituiu a publicação.")] DateOnly Data,
    [property: Description("Endereço do documento principal; nulo enquanto a cópia ao acervo não terminou ou o ato não foi divulgado.")] Uri? DocumentoUrl)
{
    internal static SubstituicaoDoEventoResponse De(SubstituicaoDoEvento substituicao) =>
        new(substituicao.AtoId, substituicao.Titulo, substituicao.Data, substituicao.DocumentoUrl);
}
