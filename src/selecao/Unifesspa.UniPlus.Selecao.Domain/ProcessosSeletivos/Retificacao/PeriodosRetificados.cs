namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Os períodos que a retificação grava nas fases e nas etapas que o processo já tem, cada parte achada pela chave que ela tem no
/// documento. A chave de pré-análise da fase também acompanha a declaração recebida.
/// </summary>
/// <param name="Fases">O início, o fim e a pré-análise de cada fase do cronograma, na ordem do documento.</param>
/// <param name="Etapas">O início e o fim de cada etapa, na ordem do documento.</param>
public sealed record PeriodosRetificados(
    IReadOnlyList<PeriodosRetificados.Periodo> Fases,
    IReadOnlyList<PeriodosRetificados.Periodo> Etapas)
{
    /// <summary>O início e o fim, em UTC, da parte que tem a chave, e a posição em que ela veio na lista do documento.</summary>
    public sealed record Periodo(string Chave, int PosicaoNoDocumento, DateTimeOffset? Inicio, DateTimeOffset? Fim)
    {
        public bool IncluiPreAnalise { get; init; }
        public string? EtapaDePreAnaliseChave { get; init; }
    }

    /// <summary>Os períodos que o documento declara, parte por parte, como foram escritos.</summary>
    public static PeriodosRetificados Das(DeclaracoesDoDocumento declaracoes)
    {
        ArgumentNullException.ThrowIfNull(declaracoes);

        return new(
            [.. declaracoes.Fases.Select(static fase => new Periodo(fase.Chave, fase.PosicaoNoDocumento, fase.Janela.Inicio, fase.Janela.Fim)
                { IncluiPreAnalise = true, EtapaDePreAnaliseChave = fase.EtapaDePreAnaliseChave })],
            [.. declaracoes.Etapas.Select(static etapa => new Periodo(etapa.Chave, etapa.PosicaoNoDocumento, etapa.Janela.Inicio, etapa.Janela.Fim))]);
    }

    /// <summary>
    /// Só os períodos das partes que a configuração já tem. A parte que o documento incluiu não tem o que retificar: o corte da
    /// retificação a recusa, e a conferência dos prazos julga o cronograma que o processo já tem.
    /// </summary>
    public PeriodosRetificados SomenteDasPartesDe(ConfiguracaoDeclarada declaracao)
    {
        ArgumentNullException.ThrowIfNull(declaracao);

        HashSet<string> fases = [.. declaracao.Cronograma.CronogramaFases.Select(static fase => fase.Chave.Valor)];
        HashSet<string> etapas = [.. declaracao.Avaliacao.Etapas.Select(static etapa => etapa.Chave.Valor)];

        return new([.. Fases.Where(periodo => fases.Contains(periodo.Chave))], [.. Etapas.Where(periodo => etapas.Contains(periodo.Chave))]);
    }

    /// <summary>
    /// Onde, no documento recebido, está cada fase e cada etapa que o processo tem: a posição canônica que as regras emitem vira a
    /// posição em que a parte veio, achada pela chave. A parte que o documento não traz fica depois das que ele trouxe, e quem a
    /// recusa é o corte da retificação.
    /// </summary>
    public OrigemNoDocumento OrigemDasPosicoes(ConfiguracaoDeclarada declaracao)
    {
        ArgumentNullException.ThrowIfNull(declaracao);

        return OrigemNoDocumento.DasPosicoes(new Dictionary<string, IReadOnlyList<int>>(StringComparer.Ordinal)
        {
            [CronogramaDoProcesso.ListaDasFases] = PosicoesNoDocumento(declaracao.Cronograma.CronogramaFases.Select(static fase => fase.Chave.Valor), Fases),
            [ListasDasEtapas.ListaDasEtapas] = PosicoesNoDocumento(declaracao.Avaliacao.Etapas.Select(static etapa => etapa.Chave.Valor), Etapas),
        });
    }

    // A parte que o documento não trouxe fica depois das que ele trouxe, na ordem canônica: a posição canônica dela pode ser a de outra
    // parte do documento, e uma recusa sobre ela apontaria a parte errada.
    private static int[] PosicoesNoDocumento(IEnumerable<string> chavesNaOrdemCanonica, IReadOnlyList<Periodo> doDocumento)
    {
        int ausentes = 0;

        return
        [
            .. chavesNaOrdemCanonica.Select(chave =>
                doDocumento.FirstOrDefault(periodo => string.Equals(periodo.Chave, chave, StringComparison.Ordinal))?.PosicaoNoDocumento
                    ?? doDocumento.Count + ausentes++),
        ];
    }
}
