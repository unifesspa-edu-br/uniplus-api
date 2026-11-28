namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O gatilho de uma exigência de documento visto pela conferência: a posição canônica da exigência na configuração, o formulário
/// que entrega a exigência, a fase em que ela é exigida, as condições de aplicação, cada uma com a cláusula a que pertence, e o
/// grupo repetível por que a exigência repete, quando repete: só nesse caso o gatilho cita os campos do grupo (UNI-REQ-0064,
/// UNI-REQ-0144).
/// </summary>
public sealed record GatilhoDaExigencia(
    int PosicaoDaExigencia, CodigoDoFormulario CodigoDoFormulario, Guid FaseId, IReadOnlyList<CondicaoGatilho> Condicoes, string? GrupoDeRepeticao = null)
{
    /// <summary>
    /// Cada dado citado, com o campo da condição que o cita no documento: a posição da exigência é a canônica, a da cláusula é a que
    /// a condição traz e a da condição é a dela dentro da cláusula, na ordem em que o gatilho as entrega.
    /// </summary>
    public IReadOnlyList<(string Campo, string Dado)> Citacoes =>
        [
            .. Condicoes
                .GroupBy(static condicao => condicao.Clausula)
                .SelectMany(clausula => clausula.Select((condicao, posicao) => (CampoDaCondicao(clausula.Key, posicao), condicao.Fato))),
        ];

    private string CampoDaCondicao(int clausula, int posicao) =>
        $"{PartesRecusadasDasExigencias.ListaDasExigencias}[{PosicaoDaExigencia}]"
        + $".{LeituraDasCondicoesDaExigencia.CampoDasCondicoes}[{clausula}][{posicao}].{LeituraDasCondicoesDaExigencia.CampoDoDado}";

    /// <summary>
    /// Um gatilho por exigência, na ordem das exigências da configuração e incluindo as sem condição, para que a
    /// posição na lista seja a da exigência no documento.
    /// </summary>
    public static IReadOnlyList<GatilhoDaExigencia> DaConfiguracao(ConfiguracaoDeclarada configuracao)
    {
        ArgumentNullException.ThrowIfNull(configuracao);

        return [.. configuracao.Exigencias.DocumentosExigidos.Select((documento, posicao) => DoDocumento(configuracao, documento, posicao))];
    }

    private static GatilhoDaExigencia DoDocumento(ConfiguracaoDeclarada configuracao, DocumentoExigido documento, int posicao) =>
        new(
            posicao,
            documento.FormularioCodigo,
            documento.ExigidoNaFaseId,
            [.. documento.Condicoes],
            RegrasDasExigencias.GrupoDaRepeticao(configuracao, documento.Id));
}
