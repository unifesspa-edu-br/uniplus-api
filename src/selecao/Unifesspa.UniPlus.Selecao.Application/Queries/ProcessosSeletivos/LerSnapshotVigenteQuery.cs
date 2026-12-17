namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;

using System.Text.Json.Nodes;

using Domain.Entities;
using Domain.Interfaces;

using DTOs;

using Services;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Kernel.Results;

public sealed record LerSnapshotVigenteQuery(Guid ProcessoSeletivoId, DateTimeOffset? Instante) : IQuery<Result<SnapshotVigenteDto>>;

public static class LerSnapshotVigenteQueryHandler
{
    public static async Task<Result<SnapshotVigenteDto>> Handle(
        LerSnapshotVigenteQuery query,
        IProcessoSeletivoRepository processos,
        IVerificadorDeAcesso verificador,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(processos);

        if (await PodeConfigurarAsync(query.ProcessoSeletivoId, processos, verificador, cancellationToken).ConfigureAwait(false))
        {
            return await ObterSnapshotVigenteQueryHandler
                .Handle(new ObterSnapshotVigenteQuery(query.ProcessoSeletivoId, query.Instante), processos, timeProvider, cancellationToken)
                .ConfigureAwait(false);
        }

        return await LerAtualAsync(query.ProcessoSeletivoId, processos, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<bool> PodeConfigurarAsync(
        Guid processoId, IProcessoSeletivoRepository processos, IVerificadorDeAcesso verificador, CancellationToken cancellationToken)
    {
        EstadoDoProcesso? estado = await processos.ObterEstadoAsync(processoId, cancellationToken).ConfigureAwait(false);
        return estado is not null
            && await AcessoAoProcesso.ConfiguraAsync(verificador, estado.UnidadeId, processoId, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<SnapshotVigenteDto>> LerAtualAsync(
        Guid processoId, IProcessoSeletivoRepository processos, CancellationToken cancellationToken)
    {
        Result<VersaoConfiguracao> atual = await VersaoAtualDoProcessoResolver
            .ResolverAsync(processoId, processos, cancellationToken)
            .ConfigureAwait(false);
        if (atual.IsFailure)
        {
            return Result<SnapshotVigenteDto>.Failure(atual.Error!);
        }

        SnapshotVigenteDto snapshot = ObterSnapshotVigenteQueryHandler.Projetar(atual.Value!);
        return Result<SnapshotVigenteDto>.Success(snapshot with { Configuracao = SoOsPublicos(snapshot.Configuracao) });
    }

    private static JsonObject SoOsPublicos(JsonNode configuracao)
    {
        JsonObject publicos = [];
        if (configuracao is JsonObject envelope)
        {
            foreach ((string bloco, JsonNode? valor) in envelope.Where(static b => ClassificacaoDosBlocosDoCertame.Publicados.Contains(b.Key)))
            {
                publicos[bloco] = bloco == "cronogramaFases"
                    ? valor is JsonObject cronograma ? ProjetarCronogramaPublico(cronograma) : null
                    : valor?.DeepClone();
            }
        }

        return publicos;
    }

    private static JsonObject ProjetarCronogramaPublico(JsonObject cronograma)
    {
        JsonObject publico = [];
        foreach ((string campo, JsonNode? valor) in cronograma)
        {
            publico[campo] = campo == "fases"
                ? valor is JsonArray fases ? new JsonArray([.. fases.Select(ProjetarFasePublica)]) : null
                : valor?.DeepClone();
        }

        return publico;
    }

    private static JsonNode? ProjetarFasePublica(JsonNode? fase)
    {
        if (fase is not JsonObject objeto)
        {
            return null;
        }

        JsonObject publico = [];
        foreach ((string campo, JsonNode? valor) in objeto.Where(static propriedade =>
            !ClassificacaoDosBlocosDoCertame.CamposInternosDaFase.Contains(propriedade.Key)))
        {
            publico[campo] = valor?.DeepClone();
        }

        return publico;
    }
}
