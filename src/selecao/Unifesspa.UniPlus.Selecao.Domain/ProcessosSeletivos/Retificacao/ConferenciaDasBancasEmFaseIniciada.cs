namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

/// <summary>Confere mudanças em bancas já presentes na versão publicada.</summary>
public static class ConferenciaDasBancasEmFaseIniciada
{
    public static IReadOnlyList<FieldError> Conferir(AlteracoesDoDocumento alteracoes, AndamentoDasFases andamento)
    {
        ArgumentNullException.ThrowIfNull(alteracoes);
        ArgumentNullException.ThrowIfNull(andamento);
        return [.. alteracoes.Itens.Select(MudancaDaBancaMantida.De).OfType<MudancaDaBancaMantida>()
            .Select(mudanca => Recusa(mudanca, andamento)).OfType<FieldError>()
            .DistinctBy(static recusa => recusa.Field, StringComparer.Ordinal)];
    }

    private static FieldError? Recusa(MudancaDaBancaMantida mudanca, AndamentoDasFases andamento)
    {
        FaseCronograma? fase = mudanca.NaEtapa ? FaseDaBancaDaEtapa(mudanca, andamento) : FaseDaBanca(mudanca, andamento);
        if (fase is null || andamento.Da(fase) == AndamentoDaFase.PorComecar) return null;
        return RecusaDaFase(fase, andamento.Da(fase), mudanca.Ponteiro, QueNaoMuda(mudanca.Assunto));
    }

    private static FieldError RecusaDaFase(FaseCronograma fase, AndamentoDaFase andamento, string ponteiro, string assunto)
    {
        string codigo = andamento == AndamentoDaFase.Concluida
            ? RetificacaoErrorCodes.FaseConcluidaAlterada : RetificacaoErrorCodes.FaseEmAndamentoAlterada;
        return new FieldError(ponteiro, new DomainError(codigo, $"A fase {fase.Citacao} já começou, e {assunto}."));
    }

    private static string QueNaoMuda(AssuntoDaBancaMantida assunto) => assunto switch
    {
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
