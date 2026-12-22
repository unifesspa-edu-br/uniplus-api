namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>As recusas do recurso que não dependem do formulário, na ordem em que a pessoa as recebe.</summary>
public static class RecusasDoRecurso
{
    private const string CampoDasDecisoes = "decisoes";

    /// <summary>O recurso é aceito da publicação do resultado até antes do fim do prazo gravado.</summary>
    public static IReadOnlyList<FieldError> DoPrazo(PrazoDeRecurso prazo, DateTimeOffset agora)
    {
        ArgumentNullException.ThrowIfNull(prazo);
        return agora >= prazo.InicioDaAdmissao && agora < prazo.FimExclusivo
            ? []
            : [new FieldError(null, new DomainError(
                RecursoErrorCodes.ForaDoPrazo, "Depois do fim do prazo, o recurso não é aceito nem alterado."))];
    }

    /// <summary>As decisões informadas: ao menos uma, cada uma só uma vez, e todas as que o recurso já contestava.</summary>
    public static IReadOnlyList<FieldError> DasDecisoes(
        IReadOnlyList<DecisaoContestada> informadas, IReadOnlyCollection<DecisaoContestada> jaContestadas)
    {
        ArgumentNullException.ThrowIfNull(informadas);
        ArgumentNullException.ThrowIfNull(jaContestadas);

        if (informadas.Count == 0)
        {
            return [Recusa(CampoDasDecisoes, RecursoErrorCodes.SemDecisaoContestada, "Informe ao menos uma decisão.")];
        }

        return jaContestadas.Except(informadas).Any()
            ? [.. Repetidas(informadas), Recusa(
                CampoDasDecisoes, RecursoErrorCodes.DecisaoRetirada,
                "O recurso apresentado não tem desistência. Mantenha as decisões já contestadas.")]
            : [.. Repetidas(informadas)];
    }

    /// <summary>As decisões informadas que não estão entre as que a pessoa pode contestar.</summary>
    public static IReadOnlyList<FieldError> DasNaoContestaveis(
        IReadOnlyList<DecisaoContestada> informadas, IReadOnlyCollection<DecisaoContestada> contestaveis)
    {
        ArgumentNullException.ThrowIfNull(informadas);
        ArgumentNullException.ThrowIfNull(contestaveis);

        return [.. informadas.Index().Where(par => !contestaveis.Contains(par.Item)).Select(static par => DecisaoNaoContestavel(par.Index))];
    }

    /// <summary>A recusa da decisão informada na posição, que não está entre as que a pessoa pode contestar.</summary>
    public static FieldError DecisaoNaoContestavel(int posicao) => Recusa(
        Campo(posicao), RecursoErrorCodes.DecisaoNaoContestavel, "Esta decisão não está entre as que você pode contestar neste prazo.");

    private static IEnumerable<FieldError> Repetidas(IReadOnlyList<DecisaoContestada> informadas) =>
        informadas.Index().Where(par => informadas.Take(par.Index).Contains(par.Item)).Select(static par => Recusa(
            Campo(par.Index), RecursoErrorCodes.DecisaoRepetida, "Informe cada decisão uma só vez."));

    private static string Campo(int posicao) => $"{CampoDasDecisoes}[{posicao}]";

    private static FieldError Recusa(string campo, string codigo, string mensagem) => new(campo, new DomainError(codigo, mensagem));
}
