namespace Unifesspa.UniPlus.Selecao.Application.Queries.NotasDoEnem;

using Commands.NotasDoEnem;

using Domain.Errors;
using Domain.Interfaces;

using DTOs.NotasDoEnem;

using Kernel.Results;

using Services;

using Unifesspa.UniPlus.Authorization.Abstractions;

public static class ObterConflitoDoRetornoDoInepQueryHandler
{
    public static async Task<Result<ConflitoDoRetornoDoInepDto>> Handle(ObterConflitoDoRetornoDoInepQuery query,
        ResolvedorDoEscopoDeNotasDoEnem escopos, ILeitorDosConflitosDoRetornoDoInep leitor,
        IVerificadorDeAcesso verificador, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(escopos);
        ArgumentNullException.ThrowIfNull(leitor);
        ArgumentNullException.ThrowIfNull(verificador);
        Result<EscopoDeNotasDoEnem> escopo = await escopos.ResolverAsync(query.ProcessoSeletivoId, query.EtapaProcessoId,
            query.Edicao, query.VersaoConfiguracaoAutorizadaId, false, cancellationToken).ConfigureAwait(false);
        if (escopo.IsFailure) return Result<ConflitoDoRetornoDoInepDto>.Failure(escopo.Error!);
        bool pode = await ListarConflitosDoRetornoDoInepQueryHandler.PodeConsultarAsync(escopo.Value!, verificador, cancellationToken).ConfigureAwait(false);
        ConflitoDoRetornoDoInep? conflito = await leitor.ObterAsync(query.ProcessoSeletivoId, query.EtapaProcessoId,
            query.Edicao, query.OcorrenciaId, cancellationToken).ConfigureAwait(false);
        return conflito is null ? Result<ConflitoDoRetornoDoInepDto>.Failure(new DomainError(NotasDoEnemErrorCodes.ConflitoNaoEncontrado,
            "O conflito informado não pertence a esta edição do processo."))
            : Result<ConflitoDoRetornoDoInepDto>.Success(ConflitoDoRetornoDoInepMontador.Montar([conflito], escopo.Value!.Configuracao, pode, escopo.Value.EtapaProcessoId, EdicaoDoEnemDaNota.De(escopo.Value.EdicaoCodigo).Ano)[0]);
    }
}
