namespace Unifesspa.UniPlus.Configuracao.Application.Queries.DadosCandidato;

using Unifesspa.UniPlus.Application.Abstractions.Consultas;
using Unifesspa.UniPlus.Configuracao.Application.Mappings;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Leituras;

public static class ListarDadosCandidatoParaManutencaoQueryHandler
{
    public static async Task<Result<ListarDadosCandidatoParaManutencaoResult>> Handle(
        ListarDadosCandidatoParaManutencaoQuery query,
        IDadoCandidatoRepository repository,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(repository);
        Result<OrigemDado?> origem = FiltroPorCodigoPedido.Ler<OrigemDado>(query.Origem,
            new DomainError(DadoCandidatoErrorCodes.FiltroDeOrigemInvalida, "Origem inválida. Use um dos códigos publicados para a origem do dado do candidato."));
        if (origem.IsFailure)
        {
            return Result<ListarDadosCandidatoParaManutencaoResult>.Failure(origem.Error!);
        }

        (IReadOnlyList<DadoCandidato> itens, (string SortKey, Guid Id)? anterior, (string SortKey, Guid Id)? proximo) = await repository.ListarPaginadoAsync(
            query.AfterSortKey, query.AfterId, query.Limit, query.Direction, origem.Value, query.Ativo, cancellationToken).ConfigureAwait(false);
        QuantidadesDosDadosCitados quantidades = await QuantidadesDoCatalogo
            .LerAsync(repository, itens.SelectMany(static f => f.DadosCitadosNasRegrasPadrao()), cancellationToken).ConfigureAwait(false);
        return Result<ListarDadosCandidatoParaManutencaoResult>.Success(new([.. itens.Select(f => f.ToDto(quantidades))], anterior, proximo));
    }
}
