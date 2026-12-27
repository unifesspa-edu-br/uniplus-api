namespace Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosAPublicar;

using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Verificador.Contratos;

public static partial class RegistrarResultadoDaVerificacaoDoDocumentoAPublicarHandler
{
    public static async Task<IEnumerable<object>> Handle(ResultadoDaVerificacaoDeArquivo resultado,
        IDocumentoAPublicarRepository repository, IProcessoSeletivoRepository processos, IUnitOfWork unitOfWork,
        TimeProvider clock, ILogger logger, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(resultado);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(processos);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(logger);
        ConferenciaDoResultadoDaVerificacao.ValidarArquivoAdministrativo(resultado, DocumentoAPublicar.TamanhoMaximoBytes);
        Guid? processoId = await repository.ObterProcessoDoAssinadoAsync(resultado.ArquivoId, cancellationToken).ConfigureAwait(false);
        if (processoId is { } id) await processos.TravarParaLeituraAsync(id, cancellationToken).ConfigureAwait(false);
        DocumentoAPublicar? documento = await repository.ObterParaMutacaoAsync(resultado.ArquivoId, cancellationToken).ConfigureAwait(false);
        if (documento is null) { LogArquivoInexistente(logger, resultado.ArquivoId); return []; }
        if (!Aplicar(resultado, documento, clock)) { LogResultadoRepetido(logger, resultado.ArquivoId); return []; }
        await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        return documento.DequeueDomainEvents();
    }

    private static bool Aplicar(ResultadoDaVerificacaoDeArquivo resultado, DocumentoAPublicar documento, TimeProvider clock) =>
        resultado.Veredicto switch
        {
            VeredictoDaVerificacao.Verificado => documento.RegistrarVerificado(resultado.TamanhoBytes!.Value,
                resultado.HashSha256!, clock.GetUtcNow(), documento.ChaveDefinitivaPrevista, resultado.InicioConferido),
            VeredictoDaVerificacao.Recusado => documento.RegistrarRecusa(MotivosDeRecusaDoArquivo.DoContrato(resultado.Motivo)!.Value),
            _ => documento.RegistrarReenvioNecessario(),
        };

    [LoggerMessage(Level = LogLevel.Warning, Message = "Resultado da verificação do arquivo {ArquivoId} descartado: o arquivo não existe")]
    private static partial void LogArquivoInexistente(ILogger logger, Guid arquivoId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Resultado da verificação do arquivo {ArquivoId} ignorado: o arquivo não está em verificação")]
    private static partial void LogResultadoRepetido(ILogger logger, Guid arquivoId);
}
