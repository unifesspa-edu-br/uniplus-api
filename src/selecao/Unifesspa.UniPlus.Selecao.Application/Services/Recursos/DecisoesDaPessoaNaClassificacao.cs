namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A participação no resultado da classificação. No processo sem homologação das inscrições, toda inscrição enviada e não cancelada
/// é avaliada, então basta ela. Com a homologação, nem toda inscrição enviada chega à classificação, e o sistema ainda não sabe
/// quais chegaram.
/// </summary>
public sealed class DecisoesDaPessoaNaClassificacao : IDecisoesDaPessoaNoResultado
{
    public TipoMotivoDeDecisao TipoDeDecisao => TipoMotivoDeDecisao.Classificacao;

    // A classificação ainda não diz se o resultado da pessoa foi desfavorável; o edital que só dá recurso a esses fica sem resposta.
    public bool Conhece(ConfiguracaoPublicada configuracao, RecursoContraOResultado recurso)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        ArgumentNullException.ThrowIfNull(recurso);

        return !TemHomologacaoDasInscricoes(configuracao)
            && recurso.Parametros.QuemPodeRecorrer != QuemPodeRecorrer.SoQuemTeveResultadoDesfavoravel;
    }

    public Task<ParticipacaoNoResultado> ObterAsync(ResultadoRecorrivel resultado, Inscricao inscricao, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(resultado);
        ArgumentNullException.ThrowIfNull(inscricao);

        return Task.FromResult(Participacao(resultado, inscricao));
    }

    private static bool TemHomologacaoDasInscricoes(ConfiguracaoPublicada configuracao) =>
        configuracao.Cronograma.CronogramaFases.Any(static fase => fase.RegraDeHomologacao is not null);

    private static ParticipacaoNoResultado Participacao(ResultadoRecorrivel resultado, Inscricao inscricao)
    {
        if (inscricao.Estado.NumeroInscricao is null)
        {
            return ParticipacaoNoResultado.NaoParticipou;
        }

        if (TemHomologacaoDasInscricoes(resultado.Envelope.Configuracao))
        {
            return ParticipacaoNoResultado.Desconhecida;
        }

        DecisaoContestada classificacao = DecisaoContestada.Criar(
            resultado.Recurso.Lugar, TipoMotivoDeDecisao.Classificacao, alvo: null, resultado.ChamadaId);

        return ParticipacaoNoResultado.Com(new DecisaoDaPessoa(classificacao, Desfavoravel: null));
    }
}
