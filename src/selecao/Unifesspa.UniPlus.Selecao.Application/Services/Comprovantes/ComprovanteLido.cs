namespace Unifesspa.UniPlus.Selecao.Application.Services.Comprovantes;

using System.Text.Json;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Um comprovante emitido, com o titular, a versão que dá o texto a ele e a visão de quem lê. As respostas e os grupos já vêm
/// como essa visão os recebe.
/// </summary>
internal sealed record ComprovanteLido(
    Inscricao Inscricao, ComprovanteInscricao Comprovante, EnvelopeReidratado Envelope, VisaoDoComprovante Visao)
{
    public IReadOnlyDictionary<string, JsonElement> Respostas { get; } = Visao == VisaoDoComprovante.Titular
        ? Comprovante.TodasAsRespostas()
        : Comprovante.RespostasDaUnidade();

    public IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> Grupos { get; } =
        GruposPara(Comprovante, Visao);

    /// <summary>Como essa visão lê o dado identificador: completo, para o dono; mascarado, para a unidade.</summary>
    public FormaDoIdentificador FormaDosIdentificadores { get; } =
        FormaPara(Visao);

    internal static IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> GruposPara(
        ComprovanteInscricao comprovante, VisaoDoComprovante visao) =>
        visao == VisaoDoComprovante.Titular ? comprovante.GruposComNumerosDeDocumento() : comprovante.Grupos;

    internal static FormaDoIdentificador FormaPara(VisaoDoComprovante visao) =>
        visao == VisaoDoComprovante.Titular ? FormaDoIdentificador.Completo : FormaDoIdentificador.Mascarado;

    /// <summary>Os números de documento das ocorrências que essa visão recebe: nenhum, para a unidade.</summary>
    public IReadOnlyDictionary<CodigoDoDadoNaOcorrencia, JsonElement> NumerosDasOcorrencias { get; } =
        Visao == VisaoDoComprovante.Titular
            ? Comprovante.NumerosDeDocumentoDasOcorrencias()
            : new Dictionary<CodigoDoDadoNaOcorrencia, JsonElement>();
}
