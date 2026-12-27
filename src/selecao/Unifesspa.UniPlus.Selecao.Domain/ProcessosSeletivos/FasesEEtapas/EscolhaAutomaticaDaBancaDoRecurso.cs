namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

/// <summary>Dados de uma banca que atende a pessoa, na ordem em que foi declarada.</summary>
internal sealed record BancaParaRecurso(Guid Id, bool Encerrada, bool ComposicaoPronta, bool Impedida)
{
    internal bool Apta => !Encerrada && ComposicaoPronta && !Impedida;
}

internal enum SituacaoDaEscolhaDaBanca
{
    Escolhida,
    SemBancaApta,
    DestinoNaoDefinido,
}

internal sealed record ResultadoDaEscolhaDaBanca(SituacaoDaEscolhaDaBanca Situacao, Guid? BancaId);

/// <summary>Escolhe a banca no modo automático, depois de identificadas as bancas que julgam o item.</summary>
internal static class EscolhaAutomaticaDaBancaDoRecurso
{
    /// <param name="bancas">Bancas que julgam o item e atendem a pessoa, em ordem de declaração.</param>
    /// <param name="dedicadas">Se as bancas informadas são dedicadas ao recurso.</param>
    /// <param name="declaracao">Declaração comum das bancas avaliadoras, quando não há dedicadas.</param>
    /// <param name="avaliadoraId">Banca que deu o parecer, ou nulo quando não há parecer.</param>
    /// <param name="semDecisao">Quantidade de julgamentos sem decisão por banca; ausente significa zero.</param>
    internal static ResultadoDaEscolhaDaBanca Escolher(
        IReadOnlyList<BancaParaRecurso> bancas, bool dedicadas, BancaQueJulgaORecurso? declaracao,
        Guid? avaliadoraId, IReadOnlyDictionary<Guid, int> semDecisao)
    {
        ArgumentNullException.ThrowIfNull(bancas);
        ArgumentNullException.ThrowIfNull(semDecisao);
        if (dedicadas) { return PelaCarga(bancas, semDecisao); }
        if (avaliadoraId is null) { return SemParecer(bancas, declaracao); }
        return ComParecer(bancas, declaracao, avaliadoraId.Value, semDecisao);
    }

    private static ResultadoDaEscolhaDaBanca ComParecer(
        IReadOnlyList<BancaParaRecurso> bancas, BancaQueJulgaORecurso? declaracao,
        Guid avaliadoraId, IReadOnlyDictionary<Guid, int> semDecisao)
    {
        if (declaracao == BancaQueJulgaORecurso.PropriaBanca ||
            (declaracao is null && bancas.Count == 1 && bancas[0].Id == avaliadoraId))
        {
            return EscolherUma(bancas, avaliadoraId);
        }
        BancaParaRecurso[] outras = [.. bancas.Where(banca => banca.Id != avaliadoraId)];
        return declaracao == BancaQueJulgaORecurso.OutraBancaDaAnalise
            ? PelaCarga(outras, semDecisao)
            : PelaOrdem(bancas, avaliadoraId);
    }

    private static ResultadoDaEscolhaDaBanca PelaOrdem(IReadOnlyList<BancaParaRecurso> bancas, Guid avaliadoraId)
    {
        int indice = -1;
        for (int i = 0; i < bancas.Count; i++) { if (bancas[i].Id == avaliadoraId) { indice = i; break; } }
        for (int passo = 1; passo <= bancas.Count; passo++)
        {
            BancaParaRecurso banca = bancas[(indice + passo) % bancas.Count];
            if (banca.Id != avaliadoraId && banca.Apta) { return Resultado(banca.Id); }
        }
        return Resultado(null);
    }

    private static ResultadoDaEscolhaDaBanca SemParecer(IReadOnlyList<BancaParaRecurso> bancas, BancaQueJulgaORecurso? declaracao)
    {
        if (bancas.Count == 1 && declaracao != BancaQueJulgaORecurso.OutraBancaDaAnalise)
        {
            return Resultado(bancas[0].Apta ? bancas[0].Id : null);
        }
        return bancas.Any(static banca => banca.Apta) && bancas.Count > 1
            ? new(SituacaoDaEscolhaDaBanca.DestinoNaoDefinido, null)
            : Resultado(null);
    }

    private static ResultadoDaEscolhaDaBanca EscolherUma(IReadOnlyList<BancaParaRecurso> bancas, Guid id) =>
        Resultado(bancas.Any(banca => banca.Id == id && banca.Apta) ? id : null);

    private static ResultadoDaEscolhaDaBanca PelaCarga(IReadOnlyList<BancaParaRecurso> bancas, IReadOnlyDictionary<Guid, int> semDecisao) =>
        Resultado(EscolhaDaBanca.Escolher([.. bancas.Select(static banca => banca.Id)],
            bancas.Where(static banca => banca.Apta).Select(static banca => banca.Id).ToHashSet(), semDecisao));

    private static ResultadoDaEscolhaDaBanca Resultado(Guid? id) => id is null
        ? new(SituacaoDaEscolhaDaBanca.SemBancaApta, null)
        : new(SituacaoDaEscolhaDaBanca.Escolhida, id);
}
