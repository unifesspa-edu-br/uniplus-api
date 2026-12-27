namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O registro de que o julgamento de um recurso passou a uma pessoa designada na banca. Não se altera nem se exclui.</summary>
public sealed class AtribuicaoDoJulgamento : IForensicEntity
{
    public Guid Id { get; private init; }
    public Guid JulgamentoId { get; private init; }
    public Guid DesignacaoId { get; private init; }

    /// <summary>A atribuição que esta sucede, ou nula na primeira do julgamento.</summary>
    public Guid? AtribuicaoAnteriorId { get; private init; }

    public string AtribuidaPorEmissor { get; private init; } = null!;
    public string AtribuidaPorContaId { get; private init; } = null!;
    public DateTimeOffset AtribuidaEm { get; private init; }

    /// <summary>O motivo de quem atribuiu, cifrado, ou nulo quando a própria pessoa assumiu o recurso.</summary>
    public TextoSensivelCifrado? Justificativa { get; private init; }

    private AtribuicaoDoJulgamento() { }

    /// <summary>O registro de quem tomou para si o recurso; <see cref="JulgamentoDeRecurso.Assumir"/> o inclui no julgamento.</summary>
    public static AtribuicaoDoJulgamento DeQuemAssume(
        JulgamentoDeRecurso julgamento, Guid designacaoId, PessoaDaBanca quemAssume, DateTimeOffset instante)
    {
        ArgumentNullException.ThrowIfNull(quemAssume);
        return Registrar(julgamento, designacaoId, quemAssume, justificativa: null, instante);
    }

    /// <summary>
    /// O registro de quem conduz a banca e passou o recurso a outra pessoa ou a si, com a justificativa;
    /// <see cref="JulgamentoDeRecurso.Atribuir"/> o inclui no julgamento.
    /// </summary>
    public static AtribuicaoDoJulgamento DeQuemConduz(JulgamentoDeRecurso julgamento, DesignacaoNaBanca destino,
        PessoaDaBanca quemAtribui, TextoSensivelCifrado justificativa, DateTimeOffset instante)
    {
        ArgumentNullException.ThrowIfNull(destino);
        ArgumentNullException.ThrowIfNull(quemAtribui);
        ArgumentNullException.ThrowIfNull(justificativa);
        return Registrar(julgamento, destino.Id, quemAtribui, justificativa, instante);
    }

    private static AtribuicaoDoJulgamento Registrar(JulgamentoDeRecurso julgamento, Guid designacaoId, PessoaDaBanca quemAtribui,
        TextoSensivelCifrado? justificativa, DateTimeOffset instante)
    {
        ArgumentNullException.ThrowIfNull(julgamento);
        return new()
        {
            Id = Guid.CreateVersion7(),
            JulgamentoId = julgamento.Id,
            DesignacaoId = designacaoId,
            AtribuicaoAnteriorId = julgamento.AtribuicaoVigente?.Id,
            AtribuidaPorEmissor = quemAtribui.Emissor,
            AtribuidaPorContaId = quemAtribui.ContaId,
            AtribuidaEm = JanelaDeTempo.EmUtc(instante)!.Value,
            Justificativa = justificativa,
        };
    }
}
