namespace Unifesspa.UniPlus.Selecao.Application.Queries.CapacidadesNaBanca;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

using Wolverine.Attributes;

/// <summary>
/// Responde as capacidades da pessoa nas bancas do processo, sem registrar acesso. O processo que não existe é recusado como
/// em qualquer leitura; o processo sem banca elegível responde tudo falso.
/// </summary>
public static class ObterCapacidadesNaBancaQueryHandler
{
    [NonTransactional]
    public static async Task<Result<CapacidadesNaBancaDto>> Handle(
        ObterCapacidadesNaBancaQuery query,
        ResolvedorDoAtoDaBancaDoInep contextos,
        ResolvedorDoAtoDaBancaDaHomologacao homologacao,
        IVerificadorDeAcesso verificador,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(contextos);
        ArgumentNullException.ThrowIfNull(homologacao);

        Result<IReadOnlyList<AtoAutorizadoDaBanca>> doProcesso = await contextos
            .ContextosAsync(query.ProcessoSeletivoId, cancellationToken)
            .ConfigureAwait(false);

        if (doProcesso.IsFailure) return Result<CapacidadesNaBancaDto>.Failure(doProcesso.Error!);
        Result<CapacidadesNaBancaDto> capacidades = await CapacidadesNosAtosDoInep
            .ConsultarAsync(verificador, query.ProcessoSeletivoId, doProcesso.Value!, cancellationToken).ConfigureAwait(false);
        if (capacidades.IsFailure) return capacidades;
        return await CombinarAsync(capacidades.Value!, homologacao, verificador, query.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<CapacidadesNaBancaDto>> CombinarAsync(
        CapacidadesNaBancaDto capacidades, ResolvedorDoAtoDaBancaDaHomologacao homologacao,
        IVerificadorDeAcesso verificador, Guid processoId, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<BancaDeHomologacaoDto>> decidir = await CapacidadeDeDecidirHomologacao
            .ConsultarAsync(homologacao, verificador, processoId, cancellationToken).ConfigureAwait(false);
        return decidir.IsFailure ? Result<CapacidadesNaBancaDto>.Failure(decidir.Error!)
            : Result<CapacidadesNaBancaDto>.Success(capacidades with { DecidirHomologacao = decidir.Value!.Count > 0, BancasDeHomologacao = decidir.Value });
    }
}
