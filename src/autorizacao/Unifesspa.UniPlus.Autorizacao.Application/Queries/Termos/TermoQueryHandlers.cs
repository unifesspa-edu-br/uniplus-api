namespace Unifesspa.UniPlus.Autorizacao.Application.Queries.Termos;

using Unifesspa.UniPlus.Autorizacao.Application.Commands.Termos;
using Unifesspa.UniPlus.Autorizacao.Application.DTOs;
using Unifesspa.UniPlus.Autorizacao.Application.Mappings;
using Unifesspa.UniPlus.Autorizacao.Domain.Entities;
using Unifesspa.UniPlus.Autorizacao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Handler da versão vigente: sem trava, porque a leitura não fixa nada; quem fixa é a criação do pedido.</summary>
public static class ObterTermoDeConfidencialidadeVigenteQueryHandler
{
    public static async Task<Result<VersaoDoTermoDto>> Handle(
        ObterTermoDeConfidencialidadeVigenteQuery query, ITermoDeConfidencialidadeRepository termos, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(termos);

        VersaoDoTermoDeConfidencialidade? vigente = await termos.ObterVigenteAsync(cancellationToken).ConfigureAwait(false);

        return vigente is null
            ? Result<VersaoDoTermoDto>.Failure(TermoHandlerErros.SemVersaoVigente())
            : Result<VersaoDoTermoDto>.Success(TermoMapping.ToDto(vigente, vigente.Id));
    }
}

/// <summary>Handler da versão pelo id, vigente ou não: o pedido guarda a versão que fixou.</summary>
public static class ObterVersaoDoTermoDeConfidencialidadeQueryHandler
{
    public static async Task<Result<VersaoDoTermoDto>> Handle(
        ObterVersaoDoTermoDeConfidencialidadeQuery query, ITermoDeConfidencialidadeRepository termos, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(termos);

        VersaoDoTermoDeConfidencialidade? versao = await termos.ObterVersaoAsync(query.Id, cancellationToken).ConfigureAwait(false);
        if (versao is null)
        {
            return Result<VersaoDoTermoDto>.Failure(TermoHandlerErros.VersaoNaoEncontrada());
        }

        VersaoDoTermoDeConfidencialidade? vigente = await termos.ObterVigenteAsync(cancellationToken).ConfigureAwait(false);
        return Result<VersaoDoTermoDto>.Success(TermoMapping.ToDto(versao, vigente?.Id));
    }
}

/// <summary>Handler do histórico das versões, sem o texto.</summary>
public static class ListarVersoesDoTermoDeConfidencialidadeQueryHandler
{
    public static async Task<Result<ListarVersoesDoTermoDeConfidencialidadeResult>> Handle(
        ListarVersoesDoTermoDeConfidencialidadeQuery query, ITermoDeConfidencialidadeRepository termos, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(termos);

        (IReadOnlyList<VersaoDoTermoDeConfidencialidade> itens, (string, Guid)? anterior, (string, Guid)? proximo) = await termos
            .ListarVersoesAsync(query.AfterSortKey, query.AfterId, query.Limit, query.Direction, cancellationToken).ConfigureAwait(false);
        Guid? vigenteId = (await termos.ObterVigenteAsync(cancellationToken).ConfigureAwait(false))?.Id;

        return Result<ListarVersoesDoTermoDeConfidencialidadeResult>.Success(
            new ListarVersoesDoTermoDeConfidencialidadeResult([.. itens.Select(v => TermoMapping.ToResumo(v, vigenteId))], anterior, proximo));
    }
}
