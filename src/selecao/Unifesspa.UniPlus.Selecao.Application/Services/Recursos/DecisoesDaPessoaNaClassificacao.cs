namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A participação no resultado da classificação publicado.
/// </summary>
public sealed class DecisoesDaPessoaNaClassificacao(IResultadoDaPessoaNaClassificacao resultados, IAtoDoProcessoRepository atos) : IDecisoesDaPessoaNoResultado
{
    public TipoMotivoDeDecisao TipoDeDecisao => TipoMotivoDeDecisao.Classificacao;

    public bool Conhece(ConfiguracaoPublicada configuracao, RecursoContraOResultado recurso)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        ArgumentNullException.ThrowIfNull(recurso);

        return ExigeCalculo(configuracao, recurso) || (!TemHomologacaoDasInscricoes(configuracao)
            && recurso.Parametros.QuemPodeRecorrer != QuemPodeRecorrer.SoQuemTeveResultadoDesfavoravel);
    }

    private static bool ExigeCalculo(ConfiguracaoPublicada configuracao, RecursoContraOResultado recurso)
    {
        if (configuracao.Avaliacao.Classificacao is null) return false;
        IEnumerable<Guid> itens = configuracao.Cronograma.CronogramaFases.SelectMany(static fase => fase.Produtos.Select(static produto => produto.Id))
            .Concat(configuracao.Avaliacao.Etapas.SelectMany(static etapa => etapa.Produtos.Select(static produto => produto.Id)));
        Guid[] correspondentes = [.. itens.Where(id => RecursoContraOResultado.Do(configuracao, id) is { } encontrado
            && encontrado.Lugar == recurso.Lugar && encontrado.Parametros == recurso.Parametros
            && encontrado.TiposDeDecisao.SequenceEqual(recurso.TiposDeDecisao))];
        return correspondentes.Length > 0 && correspondentes.All(id => ConferenciaDaExigenciaDoCalculo.Conferir(configuracao, id).CalculoExigido);
    }

    public async Task<ParticipacaoNoResultado> ObterAsync(ResultadoRecorrivel resultado, Inscricao inscricao, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(resultado);
        ArgumentNullException.ThrowIfNull(inscricao);

        IReadOnlyList<AtoDoProcesso> publicados = await atos.ListarDoProcessoAsync(inscricao.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        Guid ultimoAto = CorrecoesDosAtosDoProcesso.De(publicados).CadeiaDaPublicacao(resultado.Ato)[^1].Id;
        ResultadoDaPessoaNaClassificacao? leitura = await resultados.ObterAsync(inscricao.ProcessoSeletivoId, ultimoAto, inscricao.Id, cancellationToken).ConfigureAwait(false);
        return leitura is null ? Participacao(resultado, inscricao) : Participacao(resultado, leitura);
    }

    private static ParticipacaoNoResultado Participacao(ResultadoRecorrivel resultado, ResultadoDaPessoaNaClassificacao leitura)
    {
        if (leitura.Cursos.Count == 0) return ParticipacaoNoResultado.NaoParticipou;
        DecisaoContestada classificacao = DecisaoContestada.Criar(
            resultado.Recurso.Lugar, TipoMotivoDeDecisao.Classificacao, alvo: null, resultado.ChamadaId);
        return ParticipacaoNoResultado.Com(new DecisaoDaPessoa(classificacao,
            leitura.Sentido is { } sentido ? sentido == SentidoDoMotivo.Desfavoravel : null));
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
