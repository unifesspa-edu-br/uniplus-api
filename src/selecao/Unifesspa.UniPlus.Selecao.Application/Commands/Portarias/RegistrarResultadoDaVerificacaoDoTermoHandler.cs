namespace Unifesspa.UniPlus.Selecao.Application.Commands.Portarias;

using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Verificador.Contratos;

public static partial class RegistrarResultadoDaVerificacaoDoTermoHandler
{
    public static async Task Handle(ResultadoDaVerificacaoDeArquivo resultado,
        ITermoAssinadoDaBancaRepository repository, IUnitOfWork unitOfWork, TimeProvider clock, ILogger logger, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(resultado);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(logger);
        ConferenciaDoResultadoDaVerificacao.ValidarArquivoAdministrativo(resultado, TermoAssinadoDaBanca.TamanhoMaximoBytes);
        TermoAssinadoDaBanca? termo = await repository.ObterParaMutacaoAsync(resultado.ArquivoId, cancellationToken).ConfigureAwait(false);
        if (termo is null) { LogTermoInexistente(logger, resultado.ArquivoId); return; }
        if (!Aplicar(resultado, termo, clock.GetUtcNow())) { LogResultadoRepetido(logger, resultado.ArquivoId); return; }
        await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
    }

    private static bool Aplicar(ResultadoDaVerificacaoDeArquivo resultado, TermoAssinadoDaBanca termo, DateTimeOffset agora) =>
        resultado.Veredicto switch
        {
            VeredictoDaVerificacao.Verificado => termo.RegistrarVerificado(
                resultado.TamanhoBytes!.Value, resultado.HashSha256!, agora, termo.ChaveDefinitivaPrevista),
            VeredictoDaVerificacao.Recusado => termo.RegistrarRecusa(MotivosDeRecusaDoArquivo.DoContrato(resultado.Motivo)!.Value, agora),
            _ => termo.RegistrarReenvioNecessario(),
        };

    [LoggerMessage(Level = LogLevel.Warning, Message = "Resultado da verificação do arquivo {ArquivoId} descartado: o termo não existe")]
    private static partial void LogTermoInexistente(ILogger logger, Guid arquivoId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Resultado da verificação do arquivo {ArquivoId} ignorado: o termo não está em verificação")]
    private static partial void LogResultadoRepetido(ILogger logger, Guid arquivoId);
}
