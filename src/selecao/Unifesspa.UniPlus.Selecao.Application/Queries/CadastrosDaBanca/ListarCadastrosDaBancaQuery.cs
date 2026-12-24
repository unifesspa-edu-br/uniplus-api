namespace Unifesspa.UniPlus.Selecao.Application.Queries.CadastrosDaBanca;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>Uma página dos cadastros que a banca recebeu.</summary>
public sealed record ListarCadastrosDaBancaQuery(Guid ProcessoSeletivoId, AtoAutorizadoDaBanca AtoAutorizado, FiltroDeCadastros Filtro, PaginaPedida Pagina)
    : IQuery<Result<ListaDeCadastrosDaBanca>>
{
    /// <summary>Se a lista traz só os cadastros que estão com quem consulta.</summary>
    public bool AtribuidaAMim { get; init; }
}

public sealed record ListaDeCadastrosDaBanca(IReadOnlyList<CadastroDaBancaDto> Itens, (string SortKey, Guid Id)? Anterior,
    (string SortKey, Guid Id)? Proximo, int? Total);
