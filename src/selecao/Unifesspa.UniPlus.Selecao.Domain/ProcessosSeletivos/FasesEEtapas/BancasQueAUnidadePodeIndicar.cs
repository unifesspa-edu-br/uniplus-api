namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Diz quais bancas da competência da pessoa a unidade pode indicar para julgar o recurso.</summary>
internal static class BancasQueAUnidadePodeIndicar
{
    /// <summary>Aplica a declaração do edital ou, sem ela, permite outra banca ou a única da competência. As demais condições são conferidas à parte.</summary>
    /// <param name="bancas">As bancas que julgam o item e atendem a pessoa.</param>
    /// <param name="dedicadas">Se elas são dedicadas ao recurso; nesse caso, o parecer não conta.</param>
    /// <param name="declaracao">Quem o edital manda julgar; nula quando ele não diz.</param>
    /// <param name="parecer">O que se sabe do último parecer da decisão contestada.</param>
    internal static IReadOnlySet<Guid> PeloEdital(
        IReadOnlyList<Guid> bancas, bool dedicadas, BancaQueJulgaORecurso? declaracao, ParecerDaDecisaoContestada parecer)
    {
        if (dedicadas || (declaracao is null && bancas.Count == 1))
            return bancas.ToHashSet();
        if (parecer.Situacao == SituacaoDoParecerDaDecisao.SemParecer)
            return SemParecer(bancas, declaracao);
        if (parecer.Situacao == SituacaoDoParecerDaDecisao.Desconhecido)
            return new HashSet<Guid>();
        Guid bancaDoParecer = parecer.Parecer!.BancaId;
        return bancas.Where(banca => declaracao == BancaQueJulgaORecurso.PropriaBanca
            ? banca == bancaDoParecer
            : banca != bancaDoParecer).ToHashSet();
    }

    private static HashSet<Guid> SemParecer(IReadOnlyList<Guid> bancas, BancaQueJulgaORecurso? declaracao)
    {
        // Sem parecer, a única banca pode ser indicada, salvo quando o edital manda julgar outra. Para os demais casos, a regra da
        // indicação de quem não foi avaliado ainda não foi definida, e nenhuma banca é aceita.
        return declaracao != BancaQueJulgaORecurso.OutraBancaDaAnalise && bancas.Count == 1
            ? bancas.ToHashSet()
            : new HashSet<Guid>();
    }
}
