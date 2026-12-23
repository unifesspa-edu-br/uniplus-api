namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>A avaliação que a banca faz de uma convocação que recebeu; cada encaminhamento tem uma só.</summary>
public sealed class AvaliacaoDaConvocacao : IIdentificavel
{
    public Guid Id { get; private init; }
    public Guid EncaminhamentoId { get; private init; }

    /// <summary>A designação de quem avalia, ou nula enquanto ninguém recebeu o cadastro.</summary>
    public Guid? DesignacaoId { get; private set; }

    /// <summary>O registro do histórico que deu o cadastro a quem avalia agora.</summary>
    public Guid? AtribuicaoVigenteId { get; private set; }

    private AvaliacaoDaConvocacao() { }

    public static AvaliacaoDaConvocacao Do(EncaminhamentoDaConvocacao encaminhamento)
    {
        ArgumentNullException.ThrowIfNull(encaminhamento);
        return new() { Id = Guid.CreateVersion7(), EncaminhamentoId = encaminhamento.Id };
    }

    /// <summary>A recusa de quem quer assumir o cadastro que já tem avaliador, ou nula quando ele está livre. Não altera a avaliação.</summary>
    public DomainError? RecusaParaAssumir() => AtribuicaoVigenteId is null ? null : AvaliacaoDaConvocacaoErrors.JaAtribuida();

    /// <summary>
    /// A pessoa designada toma para si o cadastro que ainda não tem avaliador. Devolve o registro do histórico, que quem chama grava
    /// junto com a avaliação.
    /// </summary>
    /// <remarks>Quem chama confere antes que a designação está em exercício e é da banca do encaminhamento.</remarks>
    public Result<AtribuicaoDaAvaliacao> Assumir(DesignacaoNaBanca designacao, DateTimeOffset instante)
    {
        ArgumentNullException.ThrowIfNull(designacao);
        if (RecusaParaAssumir() is { } recusa)
        {
            return Result<AtribuicaoDaAvaliacao>.Failure(recusa);
        }

        AtribuicaoDaAvaliacao atribuicao = AtribuicaoDaAvaliacao.DeQuemAssume(this, designacao, instante);
        DesignacaoId = atribuicao.DesignacaoId;
        AtribuicaoVigenteId = atribuicao.Id;
        return Result<AtribuicaoDaAvaliacao>.Success(atribuicao);
    }
}
