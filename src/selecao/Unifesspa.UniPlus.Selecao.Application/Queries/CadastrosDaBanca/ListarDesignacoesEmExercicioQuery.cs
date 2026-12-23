namespace Unifesspa.UniPlus.Selecao.Application.Queries.CadastrosDaBanca;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

/// <summary>As pessoas em exercício na banca, para quem a conduz escolher a quem atribuir. A rota já conferiu que quem consulta a conduz.</summary>
public sealed record ListarDesignacoesEmExercicioQuery(AtoAutorizadoDaBanca AtoAutorizado) : IQuery<IReadOnlyList<DesignacaoEmExercicioDto>>;
