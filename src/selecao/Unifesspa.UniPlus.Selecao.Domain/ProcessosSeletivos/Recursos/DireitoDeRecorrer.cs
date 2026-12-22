namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Cruza quem pode recorrer, como o edital declara, com a participação da pessoa no resultado (UNI-REQ-0270).</summary>
public static class DireitoDeRecorrer
{
    /// <summary>As decisões que a pessoa pode contestar, ou o motivo de não poder recorrer.</summary>
    public static Result<IReadOnlyList<DecisaoContestada>> Conferir(QuemPodeRecorrer quemPode, ParticipacaoNoResultado participacao)
    {
        ArgumentNullException.ThrowIfNull(participacao);

        if (!participacao.Conhecida)
        {
            return Impedido(AindaNaoDisponivel());
        }

        return participacao.Decisoes.Count == 0 ? Impedido(NaoParticipou()) : quemPode switch
        {
            QuemPodeRecorrer.TodosOsParticipantesDoAto or QuemPodeRecorrer.CadaUmContraOProprioResultado => Contestaveis(participacao.Decisoes),
            QuemPodeRecorrer.SoQuemTeveResultadoDesfavoravel => SoAsDesfavoraveis(participacao.Decisoes),
            _ => throw new ArgumentOutOfRangeException(nameof(quemPode), quemPode, "A opção de quem pode recorrer não existe."),
        };
    }

    // Uma só decisão desconhecida já impede: a pessoa veria uma lista incompleta sem saber.
    private static Result<IReadOnlyList<DecisaoContestada>> SoAsDesfavoraveis(IReadOnlyList<DecisaoDaPessoa> decisoes)
    {
        if (decisoes.Any(static decisao => decisao.Desfavoravel is null))
        {
            return Impedido(AindaNaoDisponivel());
        }

        DecisaoDaPessoa[] desfavoraveis = [.. decisoes.Where(static decisao => decisao.Desfavoravel is true)];
        return desfavoraveis.Length == 0 ? Impedido(NaoDesfavoravel()) : Contestaveis(desfavoraveis);
    }

    private static Result<IReadOnlyList<DecisaoContestada>> Contestaveis(IReadOnlyList<DecisaoDaPessoa> decisoes) =>
        Result<IReadOnlyList<DecisaoContestada>>.Success([.. decisoes.Select(static decisao => decisao.Decisao)]);

    private static Result<IReadOnlyList<DecisaoContestada>> Impedido(DomainError motivo) =>
        Result<IReadOnlyList<DecisaoContestada>>.Failure(motivo);

    private static DomainError AindaNaoDisponivel() => new(
        RecursoErrorCodes.ResultadoAindaNaoDisponivel,
        "O sistema ainda não consegue identificar as decisões que você pode contestar neste resultado.");

    private static DomainError NaoParticipou() => new(
        RecursoErrorCodes.NaoParticipouDoResultado, "Só recorre quem participou do resultado publicado.");

    private static DomainError NaoDesfavoravel() => new(
        RecursoErrorCodes.ResultadoNaoDesfavoravel, "O edital permite recurso só a quem teve resultado desfavorável.");
}
