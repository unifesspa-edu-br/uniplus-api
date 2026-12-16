namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

/// <summary>Confere mudanças em bancas e na responsabilidade por produtos de fases iniciadas.</summary>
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
        EtapaProcesso? etapa = andamento.EtapasDaBase.FirstOrDefault(e => e.Chave.Valor == alteracao.Chave);
        FaseCronograma? fase = etapa is null ? null : andamento.FasesDaBase.FaseDaEtapa(etapa);
        return RecusaDaFase(fase, andamento, alteracao.Ponteiro, _ => "A fase já começou, e a condição do público da etapa não muda.");
    }

    private static FieldError? Recusa(AlteracoesDoDocumento.Alteracao alteracao, AndamentoDasFases andamento)
    {
        if (MudancaDaBancaMantida.De(alteracao) is { } banca) return Recusa(banca, andamento);
        if (MudancaDaBancaResponsavelDoProduto.De(alteracao) is { } produto) return Recusa(produto, andamento);
        return null;
    }

    private static FieldError? Recusa(MudancaDaBancaResponsavelDoProduto mudanca, AndamentoDasFases andamento)
    {
        EtapaProcesso? etapa = mudanca.NaEtapa
            ? andamento.EtapasDaBase.FirstOrDefault(etapa => etapa.Chave.Valor == mudanca.ChaveDoLugar) : null;
        FaseCronograma? fase = mudanca.NaEtapa
            ? etapa is null ? null : andamento.FasesDaBase.FaseDaEtapa(etapa)
            : andamento.FasesDaBase.FirstOrDefault(fase => fase.Chave.Valor == mudanca.ChaveDoLugar);
        return RecusaDaFase(fase, andamento, mudanca.Ponteiro, f => $"A fase {f.Citacao} já começou, e a banca responsável pelo resultado não muda.");
    }

    private static FieldError? Recusa(MudancaDaBancaMantida mudanca, AndamentoDasFases andamento)
    {
        FaseCronograma? fase = mudanca.NaEtapa ? FaseDaBancaDaEtapa(mudanca, andamento) : FaseDaBanca(mudanca, andamento);
        return RecusaDaFase(fase, andamento, mudanca.Ponteiro, f => $"A fase {f.Citacao} já começou, e {QueNaoMuda(mudanca.Assunto)}.");
    }

    private static FieldError? Recusa(BancaRetirada retirada, AndamentoDasFases andamento)
    {
        EtapaProcesso? etapa = retirada.NaEtapa
            ? andamento.EtapasDaBase.FirstOrDefault(etapa => etapa.Chave.Valor == retirada.ChaveDoLugar) : null;
        FaseCronograma? fase = retirada.NaEtapa
            ? etapa is null ? null : andamento.FasesDaBase.FaseDaEtapa(etapa)
            : andamento.FasesDaBase.FirstOrDefault(fase => fase.Chave.Valor == retirada.ChaveDoLugar);
        return RecusaDaFase(fase, andamento, retirada.Ponteiro,
            f => $"A fase {f.Citacao} já começou, e a banca de nome-chave '{ValorCitadoNaRecusa.De(retirada.Banca.Valor)}' não pode ser retirada.");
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
        _ => throw new ArgumentOutOfRangeException(nameof(assunto)),
    };

    private static FaseCronograma? FaseDaBanca(MudancaDaBancaMantida mudanca, AndamentoDasFases andamento) =>
        andamento.FasesDaBase.FirstOrDefault(fase => fase.Chave.Valor == mudanca.ChaveDoLugar
            && fase.BancasRequeridas.Any(banca => banca.Chave.Valor == mudanca.ChaveDaBanca));

    private static FaseCronograma? FaseDaBancaDaEtapa(MudancaDaBancaMantida mudanca, AndamentoDasFases andamento)
    {
        EtapaProcesso? etapa = andamento.EtapasDaBase.FirstOrDefault(etapa => etapa.Chave.Valor == mudanca.ChaveDoLugar
            && etapa.Bancas.Any(banca => banca.Chave.Valor == mudanca.ChaveDaBanca));
        return etapa is null ? null : andamento.FasesDaBase.FaseDaEtapa(etapa);
    }
}
