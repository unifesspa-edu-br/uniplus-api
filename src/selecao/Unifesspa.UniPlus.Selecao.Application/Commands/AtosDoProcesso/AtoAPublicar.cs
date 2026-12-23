namespace Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;

using Domain.Entities;
using Domain.ValueObjects;

using Unifesspa.UniPlus.Publicacoes.Contracts;

/// <summary>
/// A declaração do ato, a data e o assinante dele já sem lacuna e os valores conferidos que serão registrados na mesma
/// publicação.
/// </summary>
internal sealed record AtoAPublicar(
    IDadosDoAtoPublicado Dados,
    DateOnly DataDoAto,
    string Assinante,
    ProcessoDivulgadoConferido Processo,
    TipoAtoPublicadoView Tipo,
    DocumentosDoAtoConferidos Documentos,
    DateTimeOffset PublicadoEm,
    PublicacaoDoItemDoEdital? PublicacaoDoItem = null,
    string? PoliticaConfirmadaPorContaId = null)
{
    /// <summary>O cálculo da classificação que o ato corrigido publicou e a correção repete; nulo quando não há o que repetir.</summary>
    public PublicacaoDoCalculo? CalculoDoAtoCorrigido { get; init; }
}
