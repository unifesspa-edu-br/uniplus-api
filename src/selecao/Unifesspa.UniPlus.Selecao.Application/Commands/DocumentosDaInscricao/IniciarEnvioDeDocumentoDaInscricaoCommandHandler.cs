namespace Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDaInscricao;

using Domain.Entities;
using Domain.Interfaces;
using Domain.ValueObjects;

using DTOs;

using Kernel.Results;

using Services;
using Services.Inscricoes;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Persistence;

/// <summary>Confere o acesso do titular e confirma a apresentação e o arquivo pendente na mesma transação.</summary>
public static class IniciarEnvioDeDocumentoDaInscricaoCommandHandler
{
    public static async Task<Result<IniciarEnvioDeDocumentoDaInscricaoDto>> Handle(
        IniciarEnvioDeDocumentoDaInscricaoCommand command, AcessoAoDocumentoDaInscricao acesso,
        InicioDoEnvioDeDocumento inicio, ICorrecaoPendenteRepository correcoes, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(acesso);
        ArgumentNullException.ThrowIfNull(inicio);
        ArgumentNullException.ThrowIfNull(correcoes);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        Result<Inscricao> inscricao = await acesso.ResolverInscricaoAsync(command.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        return inscricao.IsFailure
            ? Result<IniciarEnvioDeDocumentoDaInscricaoDto>.Failure(inscricao.Error!)
            : await IniciarEConfirmarAsync(inscricao.Value!, command, inicio, correcoes, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<IniciarEnvioDeDocumentoDaInscricaoDto>> IniciarEConfirmarAsync(
        Inscricao inscricao, IniciarEnvioDeDocumentoDaInscricaoCommand command,
        InicioDoEnvioDeDocumento inicio, ICorrecaoPendenteRepository repositorioDeCorrecoes, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        CorrecoesDaInscricao correcoes = await repositorioDeCorrecoes.ObterDaInscricaoAsync(inscricao.Id, cancellationToken).ConfigureAwait(false);
        Result<IniciarEnvioDeDocumentoDaInscricaoDto> resultado = await inicio.IniciarAsync(inscricao, correcoes, command, cancellationToken).ConfigureAwait(false);
        if (resultado.IsFailure)
        {
            unitOfWork.DescartarAlteracoesNaoSalvas();
            return resultado;
        }
        return await ConfirmarAsync(resultado, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<IniciarEnvioDeDocumentoDaInscricaoDto>> ConfirmarAsync(
        Result<IniciarEnvioDeDocumentoDaInscricaoDto> resultado, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        try
        {
            await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
            return resultado;
        }
        catch (Exception ex) when (OptimisticConcurrencyViolation.Is(ex) || EhConflitoDeCriacao(ex))
        {
            unitOfWork.DescartarAlteracoesNaoSalvas();
            return Result<IniciarEnvioDeDocumentoDaInscricaoDto>.Failure(AcessoAoDocumentoDaInscricao.InscricaoAlterada);
        }
    }
    private static bool EhConflitoDeCriacao(Exception excecao) =>
        ConstraintVioladaNaGravacao.NomeDaConstraintViolada(excecao) is
            "ux_preenchimentos_do_formulario_formulario" or "ux_apresentacoes_de_documento_vigente";
}
