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
        bool pode = await PodeConsultarAsync(escopo.Value!, verificador, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<ConflitoDoRetornoDoInep>? conflitos = await LerAsync(query, ocorrencia, leitor, cancellationToken).ConfigureAwait(false);
        if (conflitos is null) return Result<IReadOnlyList<ConflitoDoRetornoDoInepDto>>.Failure(new DomainError(NotasDoEnemErrorCodes.ConflitoNaoEncontrado, "O conflito informado não pertence a esta edição do processo."));
        return Result<IReadOnlyList<ConflitoDoRetornoDoInepDto>>.Success(ConflitoDoRetornoDoInepMontador.Montar(conflitos, escopo.Value!.Configuracao, pode, escopo.Value.EtapaProcessoId, EdicaoDoEnemDaNota.De(escopo.Value.EdicaoCodigo).Ano));
    }

    private static async Task<IReadOnlyList<ConflitoDoRetornoDoInep>?> LerAsync(ListarConflitosDoRetornoDoInepQuery query,
        Guid? ocorrencia, ILeitorDosConflitosDoRetornoDoInep leitor, CancellationToken cancellationToken)
    {
        if (ocorrencia is null) return await leitor.ListarAsync(query.ProcessoSeletivoId, query.EtapaProcessoId, query.Edicao, cancellationToken).ConfigureAwait(false);
        ConflitoDoRetornoDoInep? conflito = await leitor.ObterAsync(query.ProcessoSeletivoId, query.EtapaProcessoId, query.Edicao, ocorrencia.Value, cancellationToken).ConfigureAwait(false);
        return conflito is null ? null : [conflito];
    }

    internal static async Task<bool> PodeConsultarAsync(EscopoDeNotasDoEnem escopo, IVerificadorDeAcesso verificador, CancellationToken cancellationToken)
    {
        AtoAutorizadoDaBanca? ato = AtoAutorizadoDaBanca.DaConsultaAoInep(escopo.VersaoConfiguracaoId, escopo.Configuracao, escopo.EtapaProcessoId);
        return ato is not null && await CapacidadesNosAtosDoInep.PodeNoContextoAsync(verificador, escopo.ProcessoSeletivoId,
            ato, PermissaoSelecao.DadosIdentificadoresConsultar, cancellationToken).ConfigureAwait(false) == ResultadoDoAcesso.Permitido;
    }
}
