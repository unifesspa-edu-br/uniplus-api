namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O registro de que uma avaliação passou a uma pessoa designada na banca. Não se altera nem se exclui.</summary>
public sealed class AtribuicaoDaAvaliacao : IForensicEntity
{
    public Guid Id { get; private init; }
    public Guid AvaliacaoId { get; private init; }
    public Guid DesignacaoId { get; private init; }

    /// <summary>A atribuição que esta sucede, ou nula na primeira da avaliação.</summary>
    public Guid? AtribuicaoAnteriorId { get; private init; }

    public string AtribuidaPorEmissor { get; private init; } = null!;
    public string AtribuidaPorContaId { get; private init; } = null!;
    public DateTimeOffset AtribuidaEm { get; private init; }

    /// <summary>O motivo de quem atribuiu, cifrado, ou nulo quando a própria pessoa assumiu o cadastro.</summary>
    public TextoSensivelCifrado? Justificativa { get; private init; }

    private AtribuicaoDaAvaliacao() { }

    /// <summary>O registro de quem tomou para si o cadastro; <see cref="AvaliacaoDaConvocacao.Assumir"/> o torna a atribuição vigente.</summary>
    public static AtribuicaoDaAvaliacao DeQuemAssume(AvaliacaoDaConvocacao avaliacao, DesignacaoNaBanca designacao, DateTimeOffset instante)
    {
        ArgumentNullException.ThrowIfNull(designacao);
        return Registrar(avaliacao, designacao, designacao.Pessoa, justificativa: null, instante);
    }

    /// <summary>
    /// O registro de quem conduz a banca e passou o cadastro a outra pessoa ou a si, com a justificativa;
    /// <see cref="AvaliacaoDaConvocacao.Atribuir"/> o torna a atribuição vigente.
    /// </summary>
    public static AtribuicaoDaAvaliacao DeQuemConduz(AvaliacaoDaConvocacao avaliacao, DesignacaoNaBanca destino, PessoaDaBanca quemAtribui,
        TextoSensivelCifrado justificativa, DateTimeOffset instante)
    {
        ArgumentNullException.ThrowIfNull(destino);
        ArgumentNullException.ThrowIfNull(quemAtribui);
        ArgumentNullException.ThrowIfNull(justificativa);
        return Registrar(avaliacao, destino, quemAtribui, justificativa, instante);
    }

    private static AtribuicaoDaAvaliacao Registrar(AvaliacaoDaConvocacao avaliacao, DesignacaoNaBanca destino, PessoaDaBanca quemAtribui,
        TextoSensivelCifrado? justificativa, DateTimeOffset instante)
    {
        ArgumentNullException.ThrowIfNull(avaliacao);
        ArgumentOutOfRangeException.ThrowIfEqual(instante, default);
        return new()
        {
            Id = Guid.CreateVersion7(),
            AvaliacaoId = avaliacao.Id,
            DesignacaoId = destino.Id,
            AtribuicaoAnteriorId = avaliacao.AtribuicaoVigenteId,
            AtribuidaPorEmissor = quemAtribui.Emissor,
            AtribuidaPorContaId = quemAtribui.ContaId,
            AtribuidaEm = JanelaDeTempo.EmUtc(instante)!.Value,
            Justificativa = justificativa,
        };
    }
}
