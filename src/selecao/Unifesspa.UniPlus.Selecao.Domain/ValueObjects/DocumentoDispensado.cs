namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>Um documento que deixou de ser pedido por causa de respostas do formulário.</summary>
/// <param name="Exigencia">A exigência do documento.</param>
/// <param name="GrupoCodigo">O grupo das pessoas, quando o documento se repete por pessoa; nulo quando é da própria pessoa candidata.</param>
/// <param name="OcorrenciaId">
/// A pessoa do grupo; nulo quando o documento é da pessoa candidata e quando a resposta dela o dispensa para o grupo inteiro.
/// </param>
/// <param name="Respostas">As respostas que o dispensaram; nunca vazia.</param>
internal sealed record DocumentoDispensado(
    DocumentoExigido Exigencia, string? GrupoCodigo, string? OcorrenciaId, IReadOnlyList<RespostaQueDispensa> Respostas);

/// <summary>Uma resposta que dispensou um documento.</summary>
/// <param name="Dado">O dado respondido.</param>
/// <param name="DaPessoaCandidata">Se quem respondeu foi a pessoa candidata, fora do grupo; falso quando é a resposta da pessoa do documento.</param>
internal readonly record struct RespostaQueDispensa(string Dado, bool DaPessoaCandidata);
