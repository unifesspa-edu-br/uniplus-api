namespace Unifesspa.UniPlus.Selecao.Application.Queries.CapacidadesNaBanca;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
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
        IVerificadorDeAcesso verificador,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(contextos);
        ArgumentNullException.ThrowIfNull(homologacao);
        ArgumentNullException.ThrowIfNull(avaliacao);

        Guid processoId = query.ProcessoSeletivoId;
        Result<CapacidadesNaBancaDto> doInep = await DoInepAsync(contextos, verificador, processoId, cancellationToken).ConfigureAwait(false);
        if (doInep.IsFailure) return doInep;
        Result<IReadOnlyList<BancaDeHomologacaoDto>> deHomologacao = await CapacidadeDeDecidirHomologacao
            .ConsultarAsync(homologacao, verificador, processoId, cancellationToken).ConfigureAwait(false);
        if (deHomologacao.IsFailure) return Result<CapacidadesNaBancaDto>.Failure(deHomologacao.Error!);
        return Combinar(doInep.Value!, deHomologacao.Value!, await avaliacao.ConsultarAsync(processoId, cancellationToken).ConfigureAwait(false));
    }

    private static async Task<Result<CapacidadesNaBancaDto>> DoInepAsync(
        ResolvedorDoAtoDaBancaDoInep contextos, IVerificadorDeAcesso verificador, Guid processoId, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<AtoAutorizadoDaBanca>> doProcesso = await contextos.ContextosAsync(processoId, cancellationToken).ConfigureAwait(false);
        return doProcesso.IsFailure
            ? Result<CapacidadesNaBancaDto>.Failure(doProcesso.Error!)
            : await CapacidadesNosAtosDoInep.ConsultarAsync(verificador, processoId, doProcesso.Value!, cancellationToken).ConfigureAwait(false);
    }

    private static Result<CapacidadesNaBancaDto> Combinar(CapacidadesNaBancaDto doInep,
        IReadOnlyList<BancaDeHomologacaoDto> deHomologacao, Result<IReadOnlyList<BancaDeAvaliacaoDto>> deAvaliacao) =>
        deAvaliacao.IsFailure
            ? Result<CapacidadesNaBancaDto>.Failure(deAvaliacao.Error!)
            : Result<CapacidadesNaBancaDto>.Success(doInep with
            {
                DecidirHomologacao = deHomologacao.Count > 0,
                BancasDeHomologacao = deHomologacao,
                BancasDeAvaliacao = deAvaliacao.Value!,
            });
}
