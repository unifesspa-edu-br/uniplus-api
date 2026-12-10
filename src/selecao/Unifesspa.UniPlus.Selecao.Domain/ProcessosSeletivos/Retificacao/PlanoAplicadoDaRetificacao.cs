namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O que retificar os períodos faz: cada fase e cada etapa que continua no processo, achada pela chave, recebe o início e o
/// fim novos, mantendo o <c>Id</c>; exigências e regras acompanham a mudança planejada. O plano guarda as próprias partes do processo, que a
/// <see cref="ConfiguracaoDeclarada"/> entrega sem copiá-las, e é calculado antes de qualquer efeito.
/// </summary>
internal sealed record PlanoAplicadoDaRetificacao(
    IReadOnlyList<(FaseCronograma Fase, PeriodosRetificados.Periodo Periodo)> Fases,
    IReadOnlyList<(EtapaProcesso Etapa, PeriodosRetificados.Periodo Periodo)> Etapas, MudancaDaConfiguracao Mudanca) : IPlanoDaEdicao
{
    /// <summary>
    /// Acha cada parte pela chave. A chave que o processo não tem é defeito de quem pediu: o corte da retificação só deixa
    /// passar parte que o processo publicado já tem.
    /// </summary>
    /// <exception cref="InvalidOperationException">Uma chave não é de nenhuma fase ou etapa do processo.</exception>
    internal static Result<PlanoAplicadoDaRetificacao> Planejar(ConfiguracaoDeclarada declaracao, PeriodosRetificados periodos, MudancaDaConfiguracao mudanca) =>
        Result<PlanoAplicadoDaRetificacao>.Success(new PlanoAplicadoDaRetificacao(
            [.. periodos.Fases.Select(periodo => (Achar(declaracao.Cronograma.CronogramaFases, static fase => fase.Chave, periodo), periodo))],
            [.. periodos.Etapas.Select(periodo => (Achar(declaracao.Avaliacao.Etapas, static etapa => etapa.Chave, periodo), periodo))], mudanca));

    public void AtualizarPartes()
    {
        foreach ((FaseCronograma fase, PeriodosRetificados.Periodo periodo) in Fases)
        {
            fase.RetificarPeriodo(periodo.Inicio, periodo.Fim);
        }

        foreach ((EtapaProcesso etapa, PeriodosRetificados.Periodo periodo) in Etapas)
        {
            etapa.RetificarPeriodo(periodo.Inicio, periodo.Fim);
        }
    }

    private static T Achar<T>(IEnumerable<T> partes, Func<T, ChaveLocal> chaveDe, PeriodosRetificados.Periodo periodo) =>
        partes.SingleOrDefault(parte => string.Equals(chaveDe(parte).Valor, periodo.Chave, StringComparison.Ordinal))
        ?? throw new InvalidOperationException(
            $"A chave '{periodo.Chave}' não é de nenhuma parte do processo, e o corte da retificação só aceita partes que ele já tem.");
}
