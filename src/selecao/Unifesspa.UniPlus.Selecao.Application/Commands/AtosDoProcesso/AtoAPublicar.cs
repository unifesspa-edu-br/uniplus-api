namespace Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;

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
    /// <summary>O prazo de recurso que a publicação abre; nulo quando o ato não abre prazo.</summary>
    public PrazoAAbrir? Prazo { get; init; }
}
