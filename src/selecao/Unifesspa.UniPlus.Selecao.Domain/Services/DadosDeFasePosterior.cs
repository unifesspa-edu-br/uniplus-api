namespace Unifesspa.UniPlus.Selecao.Domain.Services;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Diz quais dados e grupos do formulário só ficam conhecidos depois da fase em que uma etapa acontece (UNI-REQ-0077, UNI-REQ-0144). O dado
/// que a versão não situa em fase nenhuma não é de fase posterior: a falta dele é a falta de uma resposta.
/// </summary>
internal sealed class DadosDeFasePosterior
{
    private readonly OrigensDoDadoNaConfiguracaoPublicada _origens;
    private readonly FaseCronograma? _faseDaEtapa;
    private readonly OrdemDoCronograma _ordem;

    /// <param name="origens">De onde cada dado vem, na versão publicada.</param>
    /// <param name="etapa">A etapa; sem a fase dela no cronograma, nenhum dado é de fase posterior.</param>
    internal DadosDeFasePosterior(OrigensDoDadoNaConfiguracaoPublicada origens, EtapaProcesso etapa)
    {
        _origens = origens;
        _faseDaEtapa = origens.Cronograma.FaseDaEtapa(etapa);
        _ordem = OrdemDoCronograma.Do(origens.Cronograma);
    }

    internal bool Dado(string dado) => Posterior(FaseEmQueODadoFicaConhecido.Resolver(_origens, _ordem, dado).Fase);

    internal bool Grupo(string grupo) => Posterior(_origens.FaseDoGrupo(grupo));

    private bool Posterior(FaseCronograma? fase) => fase is not null && _faseDaEtapa is not null && _ordem.Posterior(fase, _faseDaEtapa);
}
