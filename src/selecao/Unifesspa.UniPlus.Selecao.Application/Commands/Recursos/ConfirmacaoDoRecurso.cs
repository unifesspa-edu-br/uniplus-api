namespace Unifesspa.UniPlus.Selecao.Application.Commands.Recursos;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Events;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

/// <summary>
/// Confirma o recebimento do recurso. Dois envios ao mesmo tempo passam os dois pela conferência; a chave única do banco deixa só o
/// primeiro, e o segundo recebe o conflito. Só a versão nova gravada avisa que há recurso a julgar.
/// </summary>
internal static class ConfirmacaoDoRecurso
{
    public static async Task<(Result<RecursoRecebidoDto> Resposta, IEnumerable<object> Eventos)> ConfirmarAsync(
        Guid processoSeletivoId, Result<VersaoRecebida> recebida, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        if (recebida.IsFailure)
        {
            unitOfWork.DescartarAlteracoesNaoSalvas();
            return (Result<RecursoRecebidoDto>.ValidationFailure(recebida.Errors), []);
        }

        return await SalvarAsync(processoSeletivoId, recebida.Value!, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<(Result<RecursoRecebidoDto> Resposta, IEnumerable<object> Eventos)> SalvarAsync(
        Guid processoSeletivoId, VersaoRecebida recebida, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        try
        {
            await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
            return (Result<RecursoRecebidoDto>.Success(new(ProjecaoDoRecurso.Recibo(recebida), recebida.Criada)), Eventos(processoSeletivoId, recebida));
        }
        catch (Exception ex) when (EhOutroEnvio(ex))
        {
            unitOfWork.DescartarAlteracoesNaoSalvas();
            return (Result<RecursoRecebidoDto>.Failure(new DomainError(
                RecursoErrorCodes.ConflitoDeConcorrencia,
                "Outro envio deste recurso foi gravado ao mesmo tempo. Abra o recurso, confira o conteúdo e tente de novo.")), []);
        }
    }

    private static IEnumerable<object> Eventos(Guid processoSeletivoId, VersaoRecebida recebida) => recebida.Criada
        ? [new RecursoApresentadoEvent(processoSeletivoId, recebida.Versao.RecursoId, recebida.Versao.ApresentadaEm)]
        : [];

    private static bool EhOutroEnvio(Exception ex) => ConstraintVioladaNaGravacao.NomeDaConstraintDeUnicidadeViolada(ex)
        is IRecursosApresentados.ChaveDaInscricaoNoPrazo or IRecursosApresentados.ChaveDoNumeroDaVersao;
}
