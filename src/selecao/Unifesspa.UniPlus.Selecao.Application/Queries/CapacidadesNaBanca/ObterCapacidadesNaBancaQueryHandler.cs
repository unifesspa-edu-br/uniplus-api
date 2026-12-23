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
        ResolvedorDoAtoDaBancaDeRecurso recurso,
        IVerificadorDeAcesso verificador,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(contextos);
        ArgumentNullException.ThrowIfNull(homologacao);
        ArgumentNullException.ThrowIfNull(recurso);

        Result<CapacidadesNaBancaDto> doInep = await DoInepAsync(contextos, verificador, query.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        if (doInep.IsFailure) return doInep;
        Result<CapacidadesNaBancaDto> comHomologacao = await ComHomologacaoAsync(
            doInep.Value!, homologacao, verificador, query.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        if (comHomologacao.IsFailure) return comHomologacao;
        return await ComRecursoAsync(comHomologacao.Value!, recurso, verificador, query.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<CapacidadesNaBancaDto>> DoInepAsync(
        ResolvedorDoAtoDaBancaDoInep contextos, IVerificadorDeAcesso verificador, Guid processoId, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<AtoAutorizadoDaBanca>> doProcesso = await contextos.ContextosAsync(processoId, cancellationToken).ConfigureAwait(false);
        return doProcesso.IsFailure
            ? Result<CapacidadesNaBancaDto>.Failure(doProcesso.Error!)
            : await CapacidadesNosAtosDoInep.ConsultarAsync(verificador, processoId, doProcesso.Value!, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<CapacidadesNaBancaDto>> ComHomologacaoAsync(
        CapacidadesNaBancaDto capacidades, ResolvedorDoAtoDaBancaDaHomologacao homologacao,
        IVerificadorDeAcesso verificador, Guid processoId, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<BancaDeHomologacaoDto>> decidir = await CapacidadeDeDecidirHomologacao
            .ConsultarAsync(homologacao, verificador, processoId, cancellationToken).ConfigureAwait(false);
        return decidir.IsFailure ? Result<CapacidadesNaBancaDto>.Failure(decidir.Error!)
            : Result<CapacidadesNaBancaDto>.Success(capacidades with { DecidirHomologacao = decidir.Value!.Count > 0, BancasDeHomologacao = decidir.Value });
    }

    private static async Task<Result<CapacidadesNaBancaDto>> ComRecursoAsync(
        CapacidadesNaBancaDto capacidades, ResolvedorDoAtoDaBancaDeRecurso recurso,
        IVerificadorDeAcesso verificador, Guid processoId, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<BancaDeRecursoDto>> julgar = await CapacidadeDeJulgarRecurso
            .ConsultarAsync(recurso, verificador, processoId, cancellationToken).ConfigureAwait(false);
        return julgar.IsFailure ? Result<CapacidadesNaBancaDto>.Failure(julgar.Error!)
            : Result<CapacidadesNaBancaDto>.Success(capacidades with { BancasDeRecurso = julgar.Value! });
    }
}
