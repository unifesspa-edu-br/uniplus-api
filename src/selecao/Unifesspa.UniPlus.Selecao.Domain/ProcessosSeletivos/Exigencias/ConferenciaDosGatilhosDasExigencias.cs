namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Fatos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

/// <summary>
/// Os dados que a condição de aplicação de uma exigência cita são conhecidos no formulário que a entrega, obrigatório ou
/// facultativo (UNI-REQ-0064, UNI-REQ-0077, UNI-REQ-0144). A recusa aponta a condição que cita o dado, pela posição no documento, e leva o
/// dado só na origem; o campo de grupo repetível só é citado pela exigência que repete por esse grupo; o texto não repete o dado nem o
/// valor de nenhuma resposta. A exigência cujo formulário o processo não tem na fase dela é recusada pela conferência das exigências
/// do formulário, e não aqui.
/// </summary>
public static class ConferenciaDosGatilhosDasExigencias
{
    public static IReadOnlyList<FieldError> Conferir(ConhecimentoDosFatos conhecimento, IReadOnlyList<GatilhoDaExigencia> gatilhos)
    {
        ArgumentNullException.ThrowIfNull(conhecimento);
        ArgumentNullException.ThrowIfNull(gatilhos);

        // A exigência se percorre na ordem em que o documento a trouxe, e cada recusa aponta a posição canônica dela.
        return [.. NaOrdemDoDocumento(conhecimento, gatilhos).SelectMany(gatilho => RecusasDoGatilho(conhecimento, gatilho))];
    }

    private static IOrderedEnumerable<GatilhoDaExigencia> NaOrdemDoDocumento(ConhecimentoDosFatos conhecimento, IReadOnlyList<GatilhoDaExigencia> gatilhos) =>
        gatilhos.OrderBy(gatilho => conhecimento.Origem.PosicaoDeOrigem(PartesRecusadasDasExigencias.ListaDasExigencias, gatilho.PosicaoDaExigencia));

    private static IEnumerable<FieldError> RecusasDoGatilho(ConhecimentoDosFatos conhecimento, GatilhoDaExigencia gatilho) =>
        conhecimento.PontoDaExigencia(gatilho.CodigoDoFormulario, gatilho.FaseId) is { } ponto
            ? gatilho.Citacoes
                .Select(citacao => (citacao.Campo, citacao.Dado, Recusa: RecusaDaCitacao(conhecimento, gatilho, citacao.Dado, ponto)))
                .Where(static citacao => citacao.Recusa is not null)
                .Select(citacao => new FieldError(citacao.Campo, citacao.Recusa!, Origem: citacao.Dado))
            : [];

    private static DomainError? RecusaDaCitacao(ConhecimentoDosFatos conhecimento, GatilhoDaExigencia gatilho, string dado, PontoDeUso ponto)
    {
        ConhecimentoNaExigencia naExigencia = conhecimento.NaExigencia(dado, ponto);

        return naExigencia.Situacao != ConhecimentoDoFatoNoPonto.Conhecido
            ? Recusa(naExigencia.Situacao)
            : naExigencia.RecusaDaFase ?? RecusaDoGrupoRepetivel(conhecimento, gatilho, dado);
    }

    private static DomainError? RecusaDoGrupoRepetivel(ConhecimentoDosFatos conhecimento, GatilhoDaExigencia gatilho, string dado)
    {
        string? grupoDoCampo = conhecimento.GrupoDoCampo(dado);

        return grupoDoCampo is null || string.Equals(grupoDoCampo, gatilho.GrupoDeRepeticao, StringComparison.Ordinal)
            ? null
            : new DomainError(
                DocumentoExigidoErrorCodes.FatoDeMembroForaDaRepeticao,
                "O fato citado na condição de aplicação da exigência é campo de grupo repetível e só é citado pela exigência que repete por esse grupo.");
    }

    private static DomainError Recusa(ConhecimentoDoFatoNoPonto conhecimento) => conhecimento switch
    {
        ConhecimentoDoFatoNoPonto.ForaDoProcesso => new(
            DocumentoExigidoErrorCodes.FatoNaoColetadoPeloProcesso,
            "O fato citado na condição de aplicação da exigência não é coletado nem derivado por este processo."),
        _ => new(
            DocumentoExigidoErrorCodes.FatoDeFormularioNaoAlcancado,
            "O fato citado na condição de aplicação da exigência não é conhecido no formulário que a entrega."),
    };
}
