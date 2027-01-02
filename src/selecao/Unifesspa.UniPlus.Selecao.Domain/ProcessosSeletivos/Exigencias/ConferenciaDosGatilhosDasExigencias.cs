namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

/// <summary>
/// Os dados que a condição de aplicação de uma exigência cita são conhecidos no formulário que a entrega, obrigatório ou
/// facultativo (UNI-REQ-0064, UNI-REQ-0077, UNI-REQ-0144), e, depois da primeira publicação, coletados em todas as versões publicadas
/// quando vêm de outro formulário. Cada ocorrência citada é conferida e recebe, no máximo, uma recusa, que aponta a condição que cita o
/// dado, pela posição no documento, e leva o dado só na origem; o campo de grupo repetível só é citado pela exigência que repete por
/// esse grupo; o texto não repete o dado nem o valor de nenhuma resposta. A exigência cujo formulário o processo não tem na fase dela
/// é recusada pela conferência das exigências do formulário, e não aqui.
/// </summary>
public static class ConferenciaDosGatilhosDasExigencias
{
    public static IReadOnlyList<FieldError> Conferir(ConhecimentoDosDados conhecimento, IReadOnlyList<GatilhoDaExigencia> gatilhos, IReadOnlySet<string> semConferir)
    {
        ArgumentNullException.ThrowIfNull(conhecimento);
        ArgumentNullException.ThrowIfNull(gatilhos);

        // A exigência se percorre na ordem em que o documento a trouxe, e cada recusa aponta a posição canônica dela.
        return [.. NaOrdemDoDocumento(conhecimento, gatilhos).SelectMany(gatilho => RecusasDoGatilho(conhecimento, gatilho, semConferir))];
    }

    /// <summary>Se alguma condição cita dado que só está em parte do documento que a leitura não adotou: o item do painel não pode aparecer cumprido.</summary>
    internal static bool AlgumaCitaDadoNaoLido(ConhecimentoDosDados conhecimento, IReadOnlyList<GatilhoDaExigencia> gatilhos) =>
        gatilhos.SelectMany(static gatilho => gatilho.Condicoes).Any(condicao => conhecimento.DependeDeDadoNaoLido(condicao.Dado));

    private static IOrderedEnumerable<GatilhoDaExigencia> NaOrdemDoDocumento(ConhecimentoDosDados conhecimento, IReadOnlyList<GatilhoDaExigencia> gatilhos) =>
        gatilhos.OrderBy(gatilho => conhecimento.Origem.PosicaoDeOrigem(PartesRecusadasDasExigencias.ListaDasExigencias, gatilho.PosicaoDaExigencia));

    private static IEnumerable<FieldError> RecusasDoGatilho(ConhecimentoDosDados conhecimento, GatilhoDaExigencia gatilho, IReadOnlySet<string> semConferir) =>
        conhecimento.PontoDaExigencia(gatilho.CodigoDoFormulario, gatilho.FaseId) is { } ponto
            ? gatilho.Citacoes.Where(citacao => !semConferir.Contains(citacao.Dado))
                .Select(citacao => (citacao.Campo, citacao.Dado, Recusa: RecusaDaCitacao(conhecimento, gatilho, citacao.Dado, ponto)))
                .Where(static citacao => citacao.Recusa is not null)
                .Select(citacao => new FieldError(citacao.Campo, citacao.Recusa!, Origem: citacao.Dado))
            : [];

    private static DomainError? RecusaDaCitacao(ConhecimentoDosDados conhecimento, GatilhoDaExigencia gatilho, string dado, PontoDeUso ponto) =>
        conhecimento.NaExigencia(dado, ponto).Recusa
        ?? RecusaDoGrupoRepetivel(conhecimento, gatilho, dado)
        ?? RecusaDaVersaoPublicada(conhecimento, dado, ponto);

    private static DomainError? RecusaDaVersaoPublicada(ConhecimentoDosDados conhecimento, string dado, PontoDeUso ponto) =>
        conhecimento.NaoGarantidoNasVersoesPublicadas(dado, ponto.Formulario?.Codigo) is null
            ? null
            : conhecimento.Publicadas.Falha ?? new DomainError(
                RetificacaoErrorCodes.DadoAusenteDeVersaoPublicada,
                "O dado citado na condição de aplicação da exigência vem de outro formulário, que não o coletou em todas as versões publicadas do edital: quem preencheu esse formulário numa versão anterior não o informou.");

    private static DomainError? RecusaDoGrupoRepetivel(ConhecimentoDosDados conhecimento, GatilhoDaExigencia gatilho, string dado)
    {
        string? grupoDoCampo = conhecimento.GrupoDoCampo(dado);

        return grupoDoCampo is null || string.Equals(grupoDoCampo, gatilho.GrupoDeRepeticao, StringComparison.Ordinal)
            ? null
            : new DomainError(
                DocumentoExigidoErrorCodes.DadoDeMembroForaDaRepeticao,
                "O dado citado na condição de aplicação da exigência é campo de grupo repetível e só é citado pela exigência que repete por esse grupo.");
    }
}
