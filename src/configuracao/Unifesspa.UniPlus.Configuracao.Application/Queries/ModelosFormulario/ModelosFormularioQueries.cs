namespace Unifesspa.UniPlus.Configuracao.Application.Queries.ModelosFormulario;

using Unifesspa.UniPlus.Application.Abstractions.Consultas;
using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Mappings;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Leituras;

/// <summary>O modelo para manutenção, ativo ou desativado; recusa com o erro de modelo não encontrado quando inexistente.</summary>
public sealed record ObterModeloFormularioQuery(Guid Id) : IQuery<Result<ModeloFormularioDto>>;

/// <summary>
/// Lista de manutenção dos modelos, paginada, com filtros opcionais: o tipo de processo (traz os
/// modelos que servem a ele, inclusive os que servem a todos), se serve à fase de inscrição e o
/// estado ativo.
/// </summary>
public sealed record ListarModelosFormularioQuery(
    string? AfterSortKey,
    Guid? AfterId, int Limit, PaginationDirection Direction, string? TipoProcessoCodigo, bool? ServeAFaseDeInscricao, bool? Ativo)
    : IQuery<ListarModelosFormularioResult>;

public sealed record ListarModelosFormularioResult(
    IReadOnlyList<ModeloFormularioDto> Items, (string SortKey, Guid Id)? Anterior, (string SortKey, Guid Id)? Proximo);

public static class ObterModeloFormularioQueryHandler
{
    public static async Task<Result<ModeloFormularioDto>> Handle(
        ObterModeloFormularioQuery query, IModeloFormularioRepository repository, IDadoCandidatoRepository dados, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(dados);
        ModeloFormulario? modelo = await repository.ObterPorIdParaLeituraAsync(query.Id, cancellationToken).ConfigureAwait(false);
        if (modelo is null)
        {
            return Result<ModeloFormularioDto>.Failure(new DomainError(ModeloFormularioErrorCodes.NaoEncontrado, "Modelo de formulário não encontrado."));
        }

        QuantidadesDosDadosCitados quantidades = await QuantidadesDoCatalogo
            .LerAsync(dados, modelo.Conteudo.DadosCitadosNasCondicoes(), cancellationToken).ConfigureAwait(false);
        return Result<ModeloFormularioDto>.Success(modelo.ToDto(quantidades));
    }
}

public static class ListarModelosFormularioQueryHandler
{
    public static async Task<ListarModelosFormularioResult> Handle(
        ListarModelosFormularioQuery query, IModeloFormularioRepository repository, IDadoCandidatoRepository dados, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(dados);

        return await ListarPaginaAsync(query, repository, dados, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<ListarModelosFormularioResult> ListarPaginaAsync(
        ListarModelosFormularioQuery query, IModeloFormularioRepository repository, IDadoCandidatoRepository dados, CancellationToken cancellationToken)
    {
        (IReadOnlyList<ModeloFormulario> itens, (string SortKey, Guid Id)? anterior, (string SortKey, Guid Id)? proximo) = await repository
            .ListarPaginadoAsync(query.AfterSortKey, query.AfterId, query.Limit, query.Direction, FiltroDe(query), cancellationToken)
            .ConfigureAwait(false);
        QuantidadesDosDadosCitados quantidades = await QuantidadesDoCatalogo
            .LerAsync(dados, itens.SelectMany(static m => m.Conteudo.DadosCitadosNasCondicoes()), cancellationToken).ConfigureAwait(false);
        return new ListarModelosFormularioResult([.. itens.Select(m => m.ToDto(quantidades))], anterior, proximo);
    }

    private static FiltroDosModelosDeFormulario FiltroDe(ListarModelosFormularioQuery query) =>
        new(string.IsNullOrWhiteSpace(query.TipoProcessoCodigo) ? null : query.TipoProcessoCodigo.Trim(), query.ServeAFaseDeInscricao, query.Ativo);
}
