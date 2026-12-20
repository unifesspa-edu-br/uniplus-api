namespace Unifesspa.UniPlus.Selecao.Application.Queries.NotasDoEnem;

using Commands.NotasDoEnem;

using Domain.Errors;
using Domain.Interfaces;

using DTOs.NotasDoEnem;

using Kernel.Results;

using Permissoes;

using Services;
using Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;

public static class ListarConflitosDoRetornoDoInepQueryHandler
{
    public static async Task<Result<IReadOnlyList<ConflitoDoRetornoDoInepDto>>> Handle(
        ListarConflitosDoRetornoDoInepQuery query, ResolvedorDoEscopoDeNotasDoEnem escopos,
        ILeitorDosConflitosDoRetornoDoInep leitor,
        IVerificadorDeAcesso verificador, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        return await ConsultarAsync(query, null, escopos, leitor, verificador, cancellationToken).ConfigureAwait(false);
    }

    internal static async Task<Result<IReadOnlyList<ConflitoDoRetornoDoInepDto>>> ConsultarAsync(
        ListarConflitosDoRetornoDoInepQuery query, Guid? ocorrencia, ResolvedorDoEscopoDeNotasDoEnem escopos,
        ILeitorDosConflitosDoRetornoDoInep leitor, IVerificadorDeAcesso verificador, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(escopos);
        ArgumentNullException.ThrowIfNull(leitor);
        ArgumentNullException.ThrowIfNull(verificador);
        Result<EscopoDeNotasDoEnem> escopo = await escopos.ResolverAsync(query.ProcessoSeletivoId, query.EtapaProcessoId,
            query.Edicao, query.VersaoConfiguracaoAutorizadaId, false, cancellationToken).ConfigureAwait(false);
        if (escopo.IsFailure) return Result<IReadOnlyList<ConflitoDoRetornoDoInepDto>>.Failure(escopo.Error!);
        DecisaoPermitida? decisao = await DecidirIdentificadorAsync(escopo.Value!, verificador, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<ConflitoDoRetornoDoInep>? conflitos = await LerAsync(query, ocorrencia, leitor, cancellationToken).ConfigureAwait(false);
        if (conflitos is null) return Result<IReadOnlyList<ConflitoDoRetornoDoInepDto>>.Failure(new DomainError(NotasDoEnemErrorCodes.ConflitoNaoEncontrado, "O conflito informado não pertence a esta edição do processo."));
        if (decisao is not null)
            await verificador.RegistrarParaCadaAsync(decisao, ResourceTiposSelecao.Inscricao,
                [.. conflitos.Select(static conflito => conflito.Inscricao.Id).Distinct()], resourceEhInscricao: true, cancellationToken).ConfigureAwait(false);
        return Result<IReadOnlyList<ConflitoDoRetornoDoInepDto>>.Success(ConflitoDoRetornoDoInepMontador.Montar(conflitos, escopo.Value!.Configuracao, decisao is not null, escopo.Value.EtapaProcessoId, EdicaoDoEnemDaNota.De(escopo.Value.EdicaoCodigo).Ano));
    }

    private static async Task<IReadOnlyList<ConflitoDoRetornoDoInep>?> LerAsync(ListarConflitosDoRetornoDoInepQuery query,
        Guid? ocorrencia, ILeitorDosConflitosDoRetornoDoInep leitor, CancellationToken cancellationToken)
    {
        if (ocorrencia is null) return await leitor.ListarAsync(query.ProcessoSeletivoId, query.EtapaProcessoId, query.Edicao, cancellationToken).ConfigureAwait(false);
        ConflitoDoRetornoDoInep? conflito = await leitor.ObterAsync(query.ProcessoSeletivoId, query.EtapaProcessoId, query.Edicao, ocorrencia.Value, cancellationToken).ConfigureAwait(false);
        return conflito is null ? null : [conflito];
    }

    internal static async Task<DecisaoPermitida?> DecidirIdentificadorAsync(EscopoDeNotasDoEnem escopo, IVerificadorDeAcesso verificador, CancellationToken cancellationToken)
    {
        AtoAutorizadoDaBanca? ato = AtoAutorizadoDaBanca.DaConsultaAoInep(escopo.VersaoConfiguracaoId, escopo.Configuracao, escopo.EtapaProcessoId);
        if (ato is null) return null;
        Result<ResourceContext> recurso = ato.Recurso(escopo.ProcessoSeletivoId, PermissaoSelecao.DadosIdentificadoresConsultar.Requisito.Sensibilidade);
        if (recurso.IsFailure) return null;
        return await verificador.AvaliarAsync(PermissaoSelecao.DadosIdentificadoresConsultar.Requisito,
            recurso.Value!, cancellationToken).ConfigureAwait(false) as DecisaoPermitida;
    }
}
