namespace Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDosPareceres;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O mínimo de cada inscrição para contar, filtrar e separar em páginas.</summary>
/// <param name="Parecer">Nula quando a inscrição não tem parecer neste resultado.</param>
internal sealed record LinhaDoParecer(Guid InscricaoId, string? NumeroDaInscricao, SentidoDoMotivo Sentido,
    IReadOnlySet<CausaDaEliminacao> Causas, SituacaoDoParecerNoCalculo? Parecer) : ILinhaDaInscricao
{
    internal string? Grupo { get; } = GrupoDeCausas.De(Causas);

    /// <summary>Se a inscrição ainda precisa de parecer para o resultado poder ser publicado.</summary>
    internal bool Pendente => Parecer is not SituacaoDoParecerNoCalculo.Vale;
}
