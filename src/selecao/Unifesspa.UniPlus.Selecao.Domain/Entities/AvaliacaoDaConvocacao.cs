namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using System.Linq.Expressions;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A avaliação que a banca faz de uma convocação que recebeu; cada encaminhamento tem uma só.</summary>
public sealed class AvaliacaoDaConvocacao : IIdentificavel
{
    private static readonly Expression<Func<AvaliacaoDaConvocacao, SituacaoDoCadastroNaBanca>> CalculoDaSituacao = avaliacao =>
        avaliacao.DesignacaoId == null ? SituacaoDoCadastroNaBanca.Disponivel : SituacaoDoCadastroNaBanca.EmAnalise;

    private static readonly Func<AvaliacaoDaConvocacao, SituacaoDoCadastroNaBanca> CalcularSituacao = CalculoDaSituacao.Compile();

    public Guid Id { get; private init; }
    public Guid EncaminhamentoId { get; private init; }

    /// <summary>A designação de quem avalia, ou nula enquanto ninguém recebeu o cadastro.</summary>
    public Guid? DesignacaoId { get; private set; }

    /// <summary>O registro do histórico que deu o cadastro a quem avalia agora.</summary>
    public Guid? AtribuicaoVigenteId { get; private set; }

    public SituacaoDoCadastroNaBanca Situacao => CalcularSituacao(this);

    private AvaliacaoDaConvocacao() { }

    /// <summary>O filtro das avaliações numa situação, pelo mesmo cálculo de <see cref="Situacao"/>.</summary>
    public static Expression<Func<AvaliacaoDaConvocacao, bool>> NaSituacao(SituacaoDoCadastroNaBanca situacao) =>
        Expression.Lambda<Func<AvaliacaoDaConvocacao, bool>>(
            Expression.Equal(CalculoDaSituacao.Body, Expression.Constant(situacao)), CalculoDaSituacao.Parameters);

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
        return TornarVigente(atribuicao);
    }

    /// <summary>A recusa de passar o cadastro a quem já o tem, ou nula quando ele está livre ou com outra pessoa. Não altera a avaliação.</summary>
    public DomainError? RecusaParaAtribuir(DesignacaoNaBanca destino)
    {
        ArgumentNullException.ThrowIfNull(destino);
        return DesignacaoId == destino.Id ? AvaliacaoDaConvocacaoErrors.JaComAPessoaEscolhida() : null;
    }

    /// <summary>
    /// Quem conduz a banca passa o cadastro, livre ou de outra pessoa, à designação escolhida. Devolve o registro do histórico, que sucede
    /// o anterior e que quem chama grava junto com a avaliação.
    /// </summary>
    /// <remarks>Quem chama confere antes que a designação de destino está em exercício e é da banca do encaminhamento.</remarks>
    public Result<AtribuicaoDaAvaliacao> Atribuir(DesignacaoNaBanca destino, PessoaDaBanca quemAtribui, TextoSensivelCifrado justificativa,
        DateTimeOffset instante) =>
        RecusaParaAtribuir(destino) is { } recusa
            ? Result<AtribuicaoDaAvaliacao>.Failure(recusa)
            : TornarVigente(AtribuicaoDaAvaliacao.DeQuemConduz(this, destino, quemAtribui, justificativa, instante));

    private Result<AtribuicaoDaAvaliacao> TornarVigente(AtribuicaoDaAvaliacao atribuicao)
    {
        DesignacaoId = atribuicao.DesignacaoId;
        AtribuicaoVigenteId = atribuicao.Id;
        return Result<AtribuicaoDaAvaliacao>.Success(atribuicao);
    }
}
