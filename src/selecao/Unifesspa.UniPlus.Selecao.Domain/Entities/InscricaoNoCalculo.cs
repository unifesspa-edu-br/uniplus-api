namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;

/// <summary>O que um cálculo da classificação registrado concluiu sobre uma inscrição, juntando todas as ofertas de curso que ela escolheu.</summary>
public sealed class InscricaoNoCalculo
{
    public Guid CalculoId { get; private init; }
    public Guid InscricaoId { get; private init; }

    /// <summary>Desfavorável só para quem foi eliminado em todas as ofertas de curso em que participa.</summary>
    public SentidoDoMotivo Sentido { get; private init; }

    /// <summary>
    /// O de <see cref="ResumoDaSituacaoDaInscricao"/>. É dado pessoal e não sai em resposta,
    /// mensagem nem registro.
    /// </summary>
    public string ResumoDaSituacao { get; private init; } = null!;

    /// <summary>A inscrição ocupou vaga em alguma oferta de curso.</summary>
    public bool TemVaga { get; private init; }

    private InscricaoNoCalculo()
    {
    }

    /// <param name="participacoes">Todas as participações da inscrição no cálculo, agrupadas pelo identificador dela.</param>
    internal static InscricaoNoCalculo Registrar(
        CalculoDaClassificacao calculo, IGrouping<Guid, ParticipacaoNoCalculo> participacoes, string resumoDaSituacao)
    {
        ArgumentNullException.ThrowIfNull(calculo);
        ArgumentNullException.ThrowIfNull(participacoes);
        return new()
        {
            CalculoId = calculo.Id,
            InscricaoId = participacoes.Key,
            Sentido = SentidoDe(participacoes),
            ResumoDaSituacao = resumoDaSituacao,
            TemVaga = participacoes.Any(static participacao => participacao.Vaga is not null),
        };
    }

    private static SentidoDoMotivo SentidoDe(IEnumerable<ParticipacaoNoCalculo> participacoes) =>
        ClassificacaoCalculada.EliminadaEmTodosOsCursos(participacoes.Select(static participacao => participacao.Situacao))
            ? SentidoDoMotivo.Desfavoravel
            : SentidoDoMotivo.Favoravel;
}
