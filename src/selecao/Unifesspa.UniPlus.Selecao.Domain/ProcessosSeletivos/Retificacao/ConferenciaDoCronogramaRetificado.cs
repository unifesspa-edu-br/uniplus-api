namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class ConferenciaDoCronogramaRetificado
{
    internal static IReadOnlyList<FieldError> Conferir(AlteracoesDoDocumento alteracoes, AndamentoDasFases andamento,
        IEnumerable<FaseCronograma> fasesNovas, IEnumerable<EtapaProcesso> etapasNovas)
    {
        return [.. FasesIniciadasRetiradas(alteracoes, andamento, fasesNovas),
            .. EtapasIniciadasRetiradas(alteracoes, andamento, etapasNovas)];
    }

    private static IEnumerable<FieldError> FasesIniciadasRetiradas(AlteracoesDoDocumento alteracoes, AndamentoDasFases andamento,
        IEnumerable<FaseCronograma> fasesNovas)
    {
        HashSet<Guid> fasesRestantes = [.. fasesNovas.Select(static fase => fase.TipoFaseOrigemId)];
        return andamento.FasesDaBase.Where(fase => Retirada(alteracoes, AlteracoesDoDocumento.BlocoDasFases, fase.Chave.Valor)
                && NaoPodeSair(fase, andamento, fasesRestantes))
            .Select(fase => Recusa(alteracoes, AlteracoesDoDocumento.BlocoDasFases, fase.Chave.Valor,
                FaseCronogramaErrorCodes.FaseIniciadaNaoSaiDoCronograma, $"A fase {andamento.Dados.FasesIniciadas.CitacaoPublicada(fase)} já começou e por isso não pode sair do cronograma."));
    }

    // A chamada guarda a chave da fase: ela não sai nem para dar lugar a outra do mesmo tipo.
    private static bool NaoPodeSair(FaseCronograma fase, AndamentoDasFases andamento, HashSet<Guid> fasesRestantes) =>
        andamento.Dados.FasesIniciadas.TemChamada(fase)
        || (!fasesRestantes.Contains(fase.TipoFaseOrigemId)
            && (andamento.Dados.FasesIniciadas.Contem(fase.TipoFaseOrigemId) || TemItemDaFase(fase, andamento)));

    private static IEnumerable<FieldError> EtapasIniciadasRetiradas(AlteracoesDoDocumento alteracoes, AndamentoDasFases andamento,
        IEnumerable<EtapaProcesso> etapasNovas)
    {
        HashSet<Guid> etapasRestantes = [.. etapasNovas.Select(static etapa => etapa.Id)];
        HashSet<Guid> etapasIniciadas = [.. andamento.Dados.FasesIniciadas.EtapasRemovidas(etapasNovas).Select(static etapa => etapa.Id)];
        return andamento.EtapasDaBase.Where(etapa => Retirada(alteracoes, AlteracoesDoDocumento.BlocoDasEtapas, etapa.Chave.Valor) && !etapasRestantes.Contains(etapa.Id)
                && (etapasIniciadas.Contains(etapa.Id) || TemItemDaEtapa(etapa, andamento)))
            .Select(etapa => Recusa(alteracoes, AlteracoesDoDocumento.BlocoDasEtapas, etapa.Chave.Valor,
                FaseCronogramaErrorCodes.EtapaIniciadaNaoSaiDoCronograma, $"A etapa '{etapa.Nome}' já começou e por isso não pode sair do cronograma."));
    }

    private static bool Retirada(AlteracoesDoDocumento alteracoes, string bloco, string chave) =>
        alteracoes.Retirada(bloco, chave) is not null;

    private static bool TemItemDaFase(FaseCronograma fase, AndamentoDasFases andamento) =>
        andamento.Dados.ItensPublicados.Any(item => IdentidadeDoItemDoEdital.LugarGravadoNaChave(item.Chave)?.TipoFaseOrigemId == fase.TipoFaseOrigemId);

    internal static bool TemItemDaEtapa(EtapaProcesso etapa, AndamentoDasFases andamento) =>
        andamento.Dados.ItensPublicados.Any(item => IdentidadeDoItemDoEdital.LugarGravadoNaChave(item.Chave)?.EtapaProcessoId == etapa.Id);

    private static FieldError Recusa(AlteracoesDoDocumento alteracoes, string bloco, string chave, string codigo, string mensagem)
    {
        string ponteiro = alteracoes.Retirada(bloco, chave)?.Ponteiro ?? string.Empty;
        return new FieldError(ponteiro, new DomainError(codigo, mensagem));
    }
}
