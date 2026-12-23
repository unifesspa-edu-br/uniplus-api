namespace Unifesspa.UniPlus.Selecao.Application.Queries.CapacidadesNaBanca;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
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
        ResolvedorDoAtoDaBancaDaClassificacao classificacao,
        IVerificadorDeAcesso verificador,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        Result<CapacidadesNaBancaDto> doInep = await DoInepAsync(contextos, verificador, query.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        if (doInep.IsFailure) return doInep;
        Result<CapacidadesNaBancaDto> comHomologacao = await ComHomologacaoAsync(
            doInep.Value!, homologacao, verificador, query.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        if (comHomologacao.IsFailure) return comHomologacao;
        return await ComClassificacaoAsync(
            comHomologacao.Value!, classificacao, verificador, query.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<CapacidadesNaBancaDto>> DoInepAsync(
        ResolvedorDoAtoDaBancaDoInep contextos, IVerificadorDeAcesso verificador, Guid processoId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(contextos);
        Result<IReadOnlyList<AtoAutorizadoDaBanca>> doProcesso = await contextos.ContextosAsync(processoId, cancellationToken).ConfigureAwait(false);

        return doProcesso.IsFailure
            ? Result<CapacidadesNaBancaDto>.Failure(doProcesso.Error!)
            : await CapacidadesNosAtosDoInep.ConsultarAsync(verificador, processoId, doProcesso.Value!, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<CapacidadesNaBancaDto>> ComHomologacaoAsync(
        CapacidadesNaBancaDto capacidades, ResolvedorDoAtoDaBancaDaHomologacao homologacao,
        IVerificadorDeAcesso verificador, Guid processoId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(homologacao);
        Result<IReadOnlyList<BancaParaEmitirParecerDto>> bancas = await CapacidadeDeEmitirParecer.ConsultarAsync(
            verificador, processoId, await homologacao.ContextosAsync(processoId, cancellationToken).ConfigureAwait(false),
            PermissaoSelecao.InscricoesEmitirParecerDeHomologacaoInscricao, cancellationToken).ConfigureAwait(false);

        return bancas.IsFailure
            ? Result<CapacidadesNaBancaDto>.Failure(bancas.Error!)
            : Result<CapacidadesNaBancaDto>.Success(capacidades with { DecidirHomologacao = bancas.Value!.Count > 0, BancasDeHomologacao = bancas.Value });
    }

    private static async Task<Result<CapacidadesNaBancaDto>> ComClassificacaoAsync(
        CapacidadesNaBancaDto capacidades, ResolvedorDoAtoDaBancaDaClassificacao classificacao,
        IVerificadorDeAcesso verificador, Guid processoId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(classificacao);
        Result<IReadOnlyList<BancaParaEmitirParecerDto>> bancas = await CapacidadeDeEmitirParecer.ConsultarAsync(
            verificador, processoId, await classificacao.ContextosAsync(processoId, cancellationToken).ConfigureAwait(false),
            PermissaoSelecao.InscricoesEmitirParecerDeClassificacao, cancellationToken).ConfigureAwait(false);

        return bancas.IsFailure
            ? Result<CapacidadesNaBancaDto>.Failure(bancas.Error!)
            : Result<CapacidadesNaBancaDto>.Success(capacidades with { EmitirParecerDaClassificacao = bancas.Value!.Count > 0, BancasDaClassificacao = bancas.Value });
    }
}
