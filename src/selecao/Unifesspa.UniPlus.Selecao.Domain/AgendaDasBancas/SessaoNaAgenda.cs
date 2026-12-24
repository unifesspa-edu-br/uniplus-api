namespace Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>Uma sessão e todas as participações que ela já teve, inclusive as que deixaram de valer.</summary>
public sealed record SessaoNaAgenda(SessaoAgendada Sessao, IReadOnlyList<ParticipacaoNaSessao> Participacoes)
{
    public IEnumerable<ParticipacaoNaSessao> Vigentes => Participacoes.Where(static participacao => participacao.Vigente);

    public IReadOnlyCollection<Guid> ConvocacoesQueJaParticiparam => [.. Participacoes.Select(static participacao => participacao.ConvocacaoId).Distinct()];
}

/// <param name="SessaoId">A sessão da participação.</param>
/// <param name="ParticipacaoId">A participação.</param>
/// <param name="ConvocacaoId">A convocação da pessoa.</param>
/// <param name="InscricaoId">A inscrição da pessoa.</param>
/// <param name="NumeroInscricao">O número da inscrição.</param>
/// <param name="Vigente">Se a pessoa ainda está nesta sessão.</param>
public sealed record ParticipacaoNaSessao(Guid SessaoId, Guid ParticipacaoId, Guid ConvocacaoId, Guid InscricaoId, string NumeroInscricao, bool Vigente)
{
    // A impressão padrão do registro não mostra o número.
    public override string ToString() => nameof(ParticipacaoNaSessao);
}
