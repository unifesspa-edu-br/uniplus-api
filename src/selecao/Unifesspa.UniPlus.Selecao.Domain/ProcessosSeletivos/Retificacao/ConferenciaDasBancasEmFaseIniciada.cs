namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

/// <summary>Confere mudanças em bancas, na unidade que cuida delas e na responsabilidade por produtos de fases iniciadas.</summary>
public static class ConferenciaDasBancasEmFaseIniciada
{
    public static IReadOnlyList<FieldError> Conferir(AlteracoesDoDocumento alteracoes, AndamentoDasFases andamento, IReadOnlyList<BancaRetirada>? retiradas = null)
    {
        ArgumentNullException.ThrowIfNull(alteracoes);
        ArgumentNullException.ThrowIfNull(andamento);
        return [.. alteracoes.Itens.Select(alteracao => Recusa(alteracao, andamento)).OfType<FieldError>()
            .DistinctBy(static recusa => recusa.Field, StringComparer.Ordinal),
            .. (retiradas ?? []).Select(retirada => Recusa(retirada, andamento)).OfType<FieldError>()];
    }

    public static IReadOnlyList<FieldError> ConferirPublico(AlteracoesDoDocumento alteracoes, AndamentoDasFases andamento)
    {
        ArgumentNullException.ThrowIfNull(alteracoes);
        ArgumentNullException.ThrowIfNull(andamento);
        return [.. alteracoes.Itens.Where(AlteracoesAceitasNaRetificacao.CondicaoDoPublicoDaEtapa)
            .DistinctBy(static item => item.Chave).Select(alteracao => RecusaDoPublico(alteracao, andamento)).OfType<FieldError>()];
    }

    private static FieldError? RecusaDoPublico(AlteracoesDoDocumento.Alteracao alteracao, AndamentoDasFases andamento)
    {
        FaseCronograma? fase = FaseDoLugar(LugarDaBanca.Etapa, alteracao.Chave!, andamento);
        return RecusaDaFase(fase, andamento, alteracao.Ponteiro, _ => "A fase já começou, e a condição do público da etapa não muda.");
    }

    private static FieldError? Recusa(AlteracoesDoDocumento.Alteracao alteracao, AndamentoDasFases andamento)
    {
        if (MudancaDaBancaMantida.De(alteracao) is { } banca) return Recusa(banca, andamento);
        if (MudancaDaBancaResponsavelDoProduto.De(alteracao) is { } produto) return Recusa(produto, andamento);
        return AlteracoesAceitasNaRetificacao.UnidadeDasBancasDaEtapa(alteracao) ? RecusaDaUnidade(alteracao, andamento) : null;
    }

    private static FieldError? RecusaDaUnidade(AlteracoesDoDocumento.Alteracao alteracao, AndamentoDasFases andamento) =>
        RecusaDaFase(FaseDoLugar(LugarDaBanca.Etapa, alteracao.Chave!, andamento), andamento, alteracao.Ponteiro,
            fase => $"A fase {fase.Citacao} já começou, e a unidade que cuida das bancas da etapa não muda.");

    private static FieldError? Recusa(MudancaDaBancaResponsavelDoProduto mudanca, AndamentoDasFases andamento)
    {
        FaseCronograma? fase = FaseDoLugar(mudanca.Lugar, mudanca.ChaveDoLugar, andamento);
        return RecusaDaFase(fase, andamento, mudanca.Ponteiro, f => $"A fase {f.Citacao} já começou, e a banca responsável pelo resultado não muda.");
    }

    private static FieldError? Recusa(MudancaDaBancaMantida mudanca, AndamentoDasFases andamento)
    {
        FaseCronograma? fase = BancaPertenceAoLugar(mudanca, andamento) ? FaseDoLugar(mudanca.Lugar, mudanca.ChaveDoLugar, andamento) : null;
        return RecusaDaFase(fase, andamento, mudanca.Ponteiro, f => $"A fase {f.Citacao} já começou, e {QueNaoMuda(mudanca.Assunto)}.");
    }

    private static FieldError? Recusa(BancaRetirada retirada, AndamentoDasFases andamento)
    {
        FaseCronograma? fase = FaseDoLugar(retirada.Lugar, retirada.ChaveDoLugar, andamento);
        return RecusaDaFase(fase, andamento, retirada.Ponteiro,
            f => $"A fase {f.Citacao} já começou, e a {retirada.Citacao} não pode ser retirada.");
    }

    private static FaseCronograma? FaseDoLugar(LugarDaBanca lugar, string chaveDoLugar, AndamentoDasFases andamento)
    {
        if (lugar == LugarDaBanca.Fase) return andamento.FasesDaBase.FirstOrDefault(fase => fase.Chave.Valor == chaveDoLugar);
        EtapaProcesso? etapa = andamento.EtapasDaBase.FirstOrDefault(etapa => etapa.Chave.Valor == chaveDoLugar);
        return etapa is null ? null : andamento.FasesDaBase.FaseDaEtapa(etapa);
    }

    private static FieldError? RecusaDaFase(FaseCronograma? fase, AndamentoDasFases andamento, string ponteiro, Func<FaseCronograma, string> mensagem)
    {
        if (fase is null || andamento.Da(fase) == AndamentoDaFase.PorComecar) return null;
        string codigo = andamento.Da(fase) == AndamentoDaFase.Concluida
            ? RetificacaoErrorCodes.FaseConcluidaAlterada : RetificacaoErrorCodes.FaseEmAndamentoAlterada;
        return new FieldError(ponteiro, new DomainError(codigo, mensagem(fase)));
    }

    private static string QueNaoMuda(AssuntoDaBancaMantida assunto) => assunto switch
    {
        AssuntoDaBancaMantida.ModalidadesDaConvocacao => "as modalidades da convocação atendidas pela banca não mudam",
        AssuntoDaBancaMantida.RegraDeDeliberacao => "a regra de deliberação da banca não muda",
        AssuntoDaBancaMantida.ItensDeConferencia => "os itens de conferência da banca não mudam",
        AssuntoDaBancaMantida.ImpedimentoDeQuemAvaliou => "a declaração de impedimento de quem avaliou na banca não muda",
        AssuntoDaBancaMantida.DeclaracoesDoRecurso => "a declaração da banca sobre o recurso não muda",
        _ => throw new ArgumentOutOfRangeException(nameof(assunto)),
    };

    private static bool BancaPertenceAoLugar(MudancaDaBancaMantida mudanca, AndamentoDasFases andamento) =>
        mudanca.Lugar == LugarDaBanca.Fase
            ? andamento.FasesDaBase.Any(fase => fase.Chave.Valor == mudanca.ChaveDoLugar
                && fase.BancasRequeridas.Any(banca => banca.Chave.Valor == mudanca.ChaveDaBanca))
            : andamento.EtapasDaBase.Any(etapa => etapa.Chave.Valor == mudanca.ChaveDoLugar
                && etapa.Bancas.Any(banca => banca.Chave.Valor == mudanca.ChaveDaBanca));
}
