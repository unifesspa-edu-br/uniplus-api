namespace Unifesspa.UniPlus.Selecao.Application.Queries.CapacidadesNaBanca;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using Wolverine.Attributes;

/// <summary>
/// Responde as capacidades da pessoa nas bancas do processo, sem registrar acesso. O processo que não existe é recusado como
/// em qualquer leitura; o processo sem banca elegível responde tudo falso, com as listas vazias.
/// </summary>
public static class ObterCapacidadesNaBancaQueryHandler
{
    [NonTransactional]
    public static async Task<Result<CapacidadesNaBancaDto>> Handle(
        ObterCapacidadesNaBancaQuery query,
        ResolvedorDoAtoDaBancaDoInep contextos,
        ResolvedorDoAtoDaBancaDaHomologacao homologacao,
        BancasEmQueAPessoaAvalia avaliacao,
        ResolvedorDoAtoDaBancaDaClassificacao classificacao,
        IVerificadorDeAcesso verificador,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(avaliacao);

        Guid processoId = query.ProcessoSeletivoId;
        Result<CapacidadesNaBancaDto> doInep = await DoInepAsync(contextos, verificador, processoId, cancellationToken).ConfigureAwait(false);
        if (doInep.IsFailure) return doInep;
        Result<IReadOnlyList<BancaParaEmitirParecerDto>> deHomologacao = await DaHomologacaoAsync(homologacao, verificador, processoId, cancellationToken).ConfigureAwait(false);
        if (deHomologacao.IsFailure) return Result<CapacidadesNaBancaDto>.Failure(deHomologacao.Error!);
        Result<IReadOnlyList<BancaDeAvaliacaoDto>> deAvaliacao = await avaliacao.ConsultarAsync(processoId, cancellationToken).ConfigureAwait(false);
        if (deAvaliacao.IsFailure) return Result<CapacidadesNaBancaDto>.Failure(deAvaliacao.Error!);
        return Combinar(doInep.Value!, deHomologacao.Value!, deAvaliacao.Value!,
            await DaClassificacaoAsync(classificacao, verificador, processoId, cancellationToken).ConfigureAwait(false));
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

    private static async Task<Result<IReadOnlyList<BancaParaEmitirParecerDto>>> DaHomologacaoAsync(
        ResolvedorDoAtoDaBancaDaHomologacao homologacao, IVerificadorDeAcesso verificador, Guid processoId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(homologacao);
        return await CapacidadeDeEmitirParecer.ConsultarAsync(
            verificador, processoId, await homologacao.ContextosAsync(processoId, cancellationToken).ConfigureAwait(false),
            PermissaoSelecao.InscricoesEmitirParecerDeHomologacaoInscricao, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<IReadOnlyList<BancaParaEmitirParecerDto>>> DaClassificacaoAsync(
        ResolvedorDoAtoDaBancaDaClassificacao classificacao, IVerificadorDeAcesso verificador, Guid processoId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(classificacao);
        return await CapacidadeDeEmitirParecer.ConsultarAsync(
            verificador, processoId, await classificacao.ContextosAsync(processoId, cancellationToken).ConfigureAwait(false),
            PermissaoSelecao.InscricoesEmitirParecerDeClassificacao, cancellationToken).ConfigureAwait(false);
    }

    private static Result<CapacidadesNaBancaDto> Combinar(
        CapacidadesNaBancaDto doInep, IReadOnlyList<BancaParaEmitirParecerDto> deHomologacao,
        IReadOnlyList<BancaDeAvaliacaoDto> deAvaliacao, Result<IReadOnlyList<BancaParaEmitirParecerDto>> daClassificacao) =>
        daClassificacao.IsFailure
            ? Result<CapacidadesNaBancaDto>.Failure(daClassificacao.Error!)
            : Result<CapacidadesNaBancaDto>.Success(doInep with
            {
                DecidirHomologacao = deHomologacao.Count > 0,
                BancasDeHomologacao = deHomologacao,
                BancasDeAvaliacao = deAvaliacao,
                EmitirParecerDaClassificacao = daClassificacao.Value!.Count > 0,
                BancasDaClassificacao = daClassificacao.Value,
            });
}
