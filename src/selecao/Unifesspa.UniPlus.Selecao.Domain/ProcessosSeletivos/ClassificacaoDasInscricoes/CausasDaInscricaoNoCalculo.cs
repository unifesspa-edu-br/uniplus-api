namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>As causas de eliminação de uma inscrição em todos os cursos de um cálculo.</summary>
public sealed record CausasDaInscricaoNoCalculo
{
    private readonly HashSet<string> _causas;

    private CausasDaInscricaoNoCalculo(HashSet<string> causas) => _causas = causas;

    /// <summary>Retorna nulo quando não há participação ou alguma participação não foi eliminada.</summary>
    public static CausasDaInscricaoNoCalculo? De(IEnumerable<(Guid Curso, ParticipacaoNoCalculo Participacao)> participacoes, AvaliacaoDeclarada avaliacao)
    {
        ArgumentNullException.ThrowIfNull(participacoes);
        ArgumentNullException.ThrowIfNull(avaliacao);
        (Guid Curso, ParticipacaoNoCalculo Participacao)[] itens = [.. participacoes];
        return itens.Length == 0 || itens.Any(static item => item.Participacao.Situacao != SituacaoDaParticipacao.Eliminada)
            ? null
            : new([.. itens.SelectMany(item => CausasDoCurso(item.Curso, item.Participacao, avaliacao))]);
    }

    private static IEnumerable<string> CausasDoCurso(Guid curso, ParticipacaoNoCalculo participacao, AvaliacaoDeclarada avaliacao) =>
        participacao.Edicoes.SelectMany(edicao => CausasDaEdicao(curso, edicao, avaliacao))
            .Prepend(new JsonObject { ["curso"] = curso }.ToJsonString());

    private static IEnumerable<string> CausasDaEdicao(Guid curso, EdicaoComparadaNaNota edicao, AvaliacaoDeclarada avaliacao)
    {
        yield return Representar(curso, edicao, null);
        foreach (EliminacaoNaEdicaoComparada eliminacao in edicao.Eliminacoes)
        {
            yield return Representar(curso, edicao, RepresentacaoDaRegraDeEliminacao.De(
                eliminacao.RegraCodigo, eliminacao.RegraVersao, CausaDaEliminacao.ParametrosDaRegra(eliminacao.PosicaoDaRegra, avaliacao)));
        }
    }

    private static string Representar(Guid curso, EdicaoComparadaNaNota edicao, JsonObject? regra) => new JsonObject
    {
        ["curso"] = curso,
        ["edicao"] = edicao.EdicaoCodigo,
        ["situacao"] = edicao.Situacao.ToString(),
        ["regra"] = regra,
    }.ToJsonString();

    public bool Equals(CausasDaInscricaoNoCalculo? other) => other is not null && _causas.SetEquals(other._causas);

    public override int GetHashCode() => _causas.Aggregate(0, static (codigo, causa) => codigo ^ StringComparer.Ordinal.GetHashCode(causa));

    /// <summary>As causas são dados pessoais e não aparecem em texto.</summary>
    public override string ToString() => "Causas da inscrição no cálculo";
}
