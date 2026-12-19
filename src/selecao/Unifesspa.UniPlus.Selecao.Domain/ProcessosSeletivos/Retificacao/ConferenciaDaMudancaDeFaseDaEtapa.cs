namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

/// <summary>A etapa que o processo mantém na fase da versão anterior não muda de fase; a fase que o documento declarou e a leitura recusou deixa a etapa onde estava.</summary>
internal static class ConferenciaDaMudancaDeFaseDaEtapa
{
    internal static IEnumerable<FieldError> Conferir(AlteracoesDoDocumento alteracoes, AndamentoDasFases andamento, IEnumerable<EtapaProcesso> etapas) =>
        alteracoes.Itens.Where(static a => a.Bloco == AlteracoesDoDocumento.BlocoDasEtapas && a.Campo == "faseChave" && a.Tipo == TipoDaAlteracao.CampoAlterado)
            .SelectMany(a => Recusas(a, andamento, etapas));

    private static List<FieldError> Recusas(AlteracoesDoDocumento.Alteracao alteracao, AndamentoDasFases andamento, IEnumerable<EtapaProcesso> etapas)
    {
        EtapaProcesso? etapa = etapas.FirstOrDefault(e => e.Chave.Valor == alteracao.Chave);
        EtapaProcesso? anterior = etapa is null ? null : andamento.EtapasDaBase.EtapaDeMesmaChave(etapa);
        if (etapa is null || anterior is null || anterior.FaseCodigo == etapa.FaseCodigo) return [];
        List<FieldError> recusas = [];
        if (andamento.Dados.FasesIniciadas.ContemEtapa(etapa.Id) || ConferenciaDoCronogramaRetificado.TemItemDaEtapa(etapa, andamento))
            recusas.Add(new FieldError(alteracao.Ponteiro, new DomainError(FaseCronogramaErrorCodes.EtapaIniciadaNaoSaiDoCronograma,
                $"A etapa '{etapa.Nome}' já começou e por isso não pode mudar de fase.")));
        FieldError? destino = RecusaDoDestino(alteracao, etapa, andamento);
        if (destino is not null) recusas.Add(destino);
        return recusas;
    }

    private static FieldError? RecusaDoDestino(AlteracoesDoDocumento.Alteracao alteracao, EtapaProcesso etapa, AndamentoDasFases andamento)
    {
        FaseCronograma? fase = andamento.FasesDaBase.FaseDaEtapa(etapa);
        string? mensagem = fase is null ? null : andamento.Da(fase) switch
        {
            AndamentoDaFase.Concluida => "A etapa não pode ir para uma fase que já terminou.",
            AndamentoDaFase.EmAndamento => "A etapa não pode ir para uma fase que já está em andamento.",
            _ => null,
        };
        return mensagem is null ? null : new FieldError(alteracao.Ponteiro, new DomainError(RetificacaoErrorCodes.EtapaNovaEmFaseIniciada, mensagem));
    }
}
