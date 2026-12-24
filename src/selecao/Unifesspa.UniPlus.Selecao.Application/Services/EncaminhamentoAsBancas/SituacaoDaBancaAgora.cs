namespace Unifesspa.UniPlus.Selecao.Application.Services.EncaminhamentoAsBancas;

using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;

/// <summary>Uma banca num instante.</summary>
/// <param name="Pronta">Se a banca pode receber convocados.</param>
/// <param name="Integrantes">Quem está em exercício, na ordem em que se mostra; vazia quando ninguém está.</param>
internal sealed record SituacaoDaBancaAgora(bool Pronta, IReadOnlyList<IntegranteEmExercicio> Integrantes);
