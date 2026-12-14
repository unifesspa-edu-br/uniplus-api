namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Ordenacao;

internal static class ConferenciaDaPreAnaliseNaRetificacao
{
    internal static IEnumerable<FieldError> Conferir(IEnumerable<FaseCronograma> fasesNovas, AndamentoDasFases andamento) =>
        OrdemDaConfiguracao.Fases(fasesNovas)
            .Select(static (fase, posicao) => (Fase: fase, Posicao: posicao))
            .SelectMany(par => Recusas(par.Fase, par.Posicao, andamento));

    private static IEnumerable<FieldError> Recusas(FaseCronograma nova, int posicao, AndamentoDasFases andamento)
    {
        FaseCronograma? anterior = andamento.FasesDaBase.FirstOrDefault(f => f.TipoFaseOrigemId == nova.TipoFaseOrigemId);
        if (anterior is null || anterior.EtapaDePreAnaliseChave == nova.EtapaDePreAnaliseChave) return [];
        AndamentoDaFase situacao = andamento.Da(anterior);
        if (situacao == AndamentoDaFase.PorComecar) return [];
        string codigo = situacao == AndamentoDaFase.Concluida
            ? RetificacaoErrorCodes.FaseConcluidaAlterada : RetificacaoErrorCodes.FaseEmAndamentoAlterada;
        return [new FieldError($"fases[{posicao}].etapaDePreAnaliseChave", new DomainError(codigo,
            $"A fase {anterior.Citacao} já começou, e sua etapa de pré-análise não muda."))];
    }
}
