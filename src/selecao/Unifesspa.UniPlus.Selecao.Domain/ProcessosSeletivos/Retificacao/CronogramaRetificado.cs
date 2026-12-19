namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Fases e etapas que saem da configuração do processo.</summary>
public sealed record CronogramaRetificado
{
    public CronogramaRetificado(AlteracoesDoDocumento alteracoes, ConfiguracaoDeclarada configuracao)
    {
        ArgumentNullException.ThrowIfNull(alteracoes);
        ArgumentNullException.ThrowIfNull(configuracao);
        IReadOnlySet<string> fases = alteracoes.ChavesDasFasesRetiradas;
        IReadOnlySet<string> etapas = alteracoes.ChavesDasEtapasRetiradas;
        FasesQueSaem = configuracao.Cronograma.CronogramaFases.Where(fase => fases.Contains(fase.Chave.Valor)).ToArray();
        EtapasQueSaem = configuracao.Avaliacao.Etapas.Where(etapa => etapas.Contains(etapa.Chave.Valor)).ToArray();
    }

    public IReadOnlyList<FaseCronograma> FasesQueSaem { get; }
    public IReadOnlyList<EtapaProcesso> EtapasQueSaem { get; }
    public bool HaRetiradas => FasesQueSaem.Count > 0 || EtapasQueSaem.Count > 0;
    internal Troca<FaseCronograma> TrocaDasFases(IEnumerable<FaseCronograma> entram) => Troca.Substituindo(FasesQueSaem, entram);
    internal Troca<EtapaProcesso> TrocaDasEtapas(IEnumerable<EtapaProcesso> entram) => Troca.Substituindo(EtapasQueSaem, entram);
}
