namespace Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;

using System.ComponentModel;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Uma pessoa em exercício na banca a quem o recurso pode ser passado.</summary>
public sealed record PessoaQuePodeReceberORecursoDto(
    [property: Description("A designação da pessoa na banca, informada ao passar o recurso a ela.")] Guid DesignacaoId,
    [property: Description("O nome informado pela unidade; nulo quando ela não o informou.")] string? Nome,
    [property: Description("A função que a pessoa exerce agora; na substituição, a de quem ela substitui.")] CodigoComRotulo<FuncaoNaBanca> Funcao);
