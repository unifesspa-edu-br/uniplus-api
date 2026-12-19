namespace Unifesspa.UniPlus.Selecao.Application.Queries.NotasDoEnem;

using Commands.NotasDoEnem;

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
        ArgumentNullException.ThrowIfNull(escopos);
        ArgumentNullException.ThrowIfNull(leitor);
        ArgumentNullException.ThrowIfNull(verificador);
        Result<EscopoDeNotasDoEnem> escopo = await escopos.ResolverAsync(query.ProcessoSeletivoId, query.EtapaProcessoId,
            query.Edicao, query.VersaoConfiguracaoAutorizadaId, false, cancellationToken).ConfigureAwait(false);
        if (escopo.IsFailure) return Result<IReadOnlyList<ConflitoDoRetornoDoInepDto>>.Failure(escopo.Error!);
        bool pode = await PodeConsultarAsync(escopo.Value!, verificador, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<ConflitoDoRetornoDoInep> conflitos = await leitor.ListarAsync(query.ProcessoSeletivoId,
            query.EtapaProcessoId, query.Edicao, cancellationToken).ConfigureAwait(false);
        return Result<IReadOnlyList<ConflitoDoRetornoDoInepDto>>.Success(ConflitoDoRetornoDoInepMontador.Montar(conflitos, escopo.Value!.Configuracao, pode, escopo.Value.EtapaProcessoId, EdicaoDoEnemDaNota.De(escopo.Value.EdicaoCodigo).Ano));
    }

    internal static async Task<bool> PodeConsultarAsync(EscopoDeNotasDoEnem escopo, IVerificadorDeAcesso verificador, CancellationToken cancellationToken)
    {
        AtoAutorizadoDaBanca? ato = AtoAutorizadoDaBanca.DaConsultaAoInep(escopo.VersaoConfiguracaoId, escopo.Configuracao, escopo.EtapaProcessoId);
        return ato is not null && await CapacidadesNosAtosDoInep.PodeNoContextoAsync(verificador, escopo.ProcessoSeletivoId,
            ato, PermissaoSelecao.DadosIdentificadoresConsultar, cancellationToken).ConfigureAwait(false) == ResultadoDoAcesso.Permitido;
    }
}
