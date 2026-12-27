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
        BancasEmQueAPessoaEmiteParecer parecer,
        BancasEmQueAPessoaAvalia avaliacao,
        CapacidadesNaAgendaDasBancas agenda,
        ResolvedorDoAtoDaBancaDeRecurso recurso,
        IVerificadorDeAcesso verificador,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(parecer);
        ArgumentNullException.ThrowIfNull(avaliacao);
        ArgumentNullException.ThrowIfNull(agenda);

        Guid processoId = query.ProcessoSeletivoId;
        Result<CapacidadesNaBancaDto> doInep = await DoInepAsync(contextos, verificador, processoId, cancellationToken).ConfigureAwait(false);
        if (doInep.IsFailure) return doInep;
        Result<IReadOnlyList<BancaParaEmitirParecerDto>> deHomologacao = await parecer.DaHomologacaoAsync(processoId, cancellationToken).ConfigureAwait(false);
        if (deHomologacao.IsFailure) return Result<CapacidadesNaBancaDto>.Failure(deHomologacao.Error!);
        Result<IReadOnlyList<BancaDeAvaliacaoDto>> deAvaliacao = await avaliacao.ConsultarAsync(processoId, cancellationToken).ConfigureAwait(false);
        if (deAvaliacao.IsFailure) return Result<CapacidadesNaBancaDto>.Failure(deAvaliacao.Error!);
        Result<CapacidadesNaBancaDto> comPareceres = Combinar(doInep.Value!, deHomologacao.Value!, deAvaliacao.Value!,
            await parecer.DaClassificacaoAsync(processoId, cancellationToken).ConfigureAwait(false));
        if (comPareceres.IsFailure) return comPareceres;
        Result<CapacidadesNaBancaDto> comRecurso = await ComRecursoAsync(comPareceres.Value!, recurso, verificador, processoId, cancellationToken).ConfigureAwait(false);
        return ComAsSessoes(comRecurso, await agenda.ConsultarAsync(processoId, cancellationToken).ConfigureAwait(false));
    }

    private static Result<CapacidadesNaBancaDto> ComAsSessoes(
        Result<CapacidadesNaBancaDto> capacidades, Result<IReadOnlyList<BancaComSessoesDto>> comSessoes)
    {
        if (capacidades.IsFailure) return capacidades;
        return comSessoes.IsSuccess
            ? Result<CapacidadesNaBancaDto>.Success(capacidades.Value! with { BancasComSessoes = comSessoes.Value! })
            : Result<CapacidadesNaBancaDto>.Failure(comSessoes.Error!);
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

    private static async Task<Result<CapacidadesNaBancaDto>> ComRecursoAsync(
        CapacidadesNaBancaDto capacidades, ResolvedorDoAtoDaBancaDeRecurso recurso,
        IVerificadorDeAcesso verificador, Guid processoId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(recurso);
        Result<IReadOnlyList<BancaDeRecursoDto>> julgar = await CapacidadeDeJulgarRecurso
            .ConsultarAsync(recurso, verificador, processoId, cancellationToken).ConfigureAwait(false);
        return julgar.IsFailure ? Result<CapacidadesNaBancaDto>.Failure(julgar.Error!)
            : Result<CapacidadesNaBancaDto>.Success(capacidades with { BancasDeRecurso = julgar.Value! });
    }
}
