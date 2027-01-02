namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Kernel.Results;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// No congelamento, os dados que os gatilhos das exigências citam são conferidos de novo contra o processo: cada dado continua coletado, derivado ou
/// calculado pelo sistema, ou é campo do grupo pelo qual a exigência se repete, e conhecido até a fase da
/// exigência que o cita (UNI-REQ-0077, UNI-REQ-0144); o dado de outro formulário vem de todas as versões
/// publicadas; e o grupo que alimenta um agregado citado é obrigatório, ele e o campo (UNI-REQ-0074). Recebe o
/// catálogo inteiro, da mesma leitura única do congelamento: a fase de um derivado depende da fase das suas
/// dependências, que o gatilho não cita.
/// </summary>
internal static class ConferenciaDosDadosDosGatilhos
{
    public static IReadOnlyList<FieldError> Conferir(
        ConfiguracaoDeclarada declaracao, IReadOnlyDictionary<string, DadoCandidatoView> catalogo, CadastrosDaConfiguracao cadastros, IReadOnlySet<string> semConferir)
    {
        ArgumentNullException.ThrowIfNull(declaracao);
        ArgumentNullException.ThrowIfNull(catalogo);
        ArgumentNullException.ThrowIfNull(cadastros);

        ConhecimentoDosDados conhecimento = ConhecimentoDosDados.Da(declaracao, cadastros);

        return
        [
            .. ConferenciaDosGatilhosDasExigencias.Conferir(conhecimento, GatilhoDaExigencia.DaConfiguracao(declaracao), semConferir),
            .. ConferenciaDasCondicoesDosItensDasBancas.Conferir(declaracao, conhecimento, catalogo.Keys.ToHashSet(StringComparer.Ordinal)),
            .. PendenciaDoGrupo(declaracao, catalogo),
        ];
    }

    /// <summary>Se alguma condição de exigência, de banca ou de público de etapa cita dado que a leitura deixou de fora: ela não foi conferida.</summary>
    public static bool AlgumaCitaDadoNaoLido(ConfiguracaoDeclarada declaracao, CadastrosDaConfiguracao cadastros)
    {
        ConhecimentoDosDados conhecimento = ConhecimentoDosDados.Da(declaracao, cadastros);
        return ConferenciaDosGatilhosDasExigencias.AlgumaCitaDadoNaoLido(conhecimento, GatilhoDaExigencia.DaConfiguracao(declaracao))
            || ConferenciaDasCondicoesDosItensDasBancas.AlgumaCitaDadoNaoLido(declaracao, conhecimento);
    }

    private static IEnumerable<FieldError> PendenciaDoGrupo(ConfiguracaoDeclarada declaracao, IReadOnlyDictionary<string, DadoCandidatoView> catalogo) =>
        PendenciasDosDados.PendenciasDeGrupoQueAlimentaAgregado(declaracao, VocabularioDeDados.MembroPorAgregado(catalogo.Values))
            .Select(static pendencia => new FieldError(null, pendencia));
}
