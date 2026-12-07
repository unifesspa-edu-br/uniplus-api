namespace Unifesspa.UniPlus.Configuracao.Application.Commands.ModelosDeDocumento;

using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;
using Unifesspa.UniPlus.Verificador.Contratos;

public static partial class RegistrarResultadoDaVerificacaoDoArquivoDoModeloHandler
{
    public static async Task<IEnumerable<object>> Handle(ResultadoDaVerificacaoDeArquivo resultado,
        IModeloDeDocumentoRepository repository, IUnitOfWork unitOfWork, TimeProvider clock, ILogger logger, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(resultado);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(logger);
        ConferenciaDoResultadoDaVerificacao.ValidarArquivoAdministrativo(resultado, ArquivoDoModeloDeDocumento.TamanhoMaximoBytes);
        ModeloDeDocumento? modelo = await repository.ObterPorArquivoIdAsync(resultado.ArquivoId, cancellationToken).ConfigureAwait(false);
        if (modelo is null) { LogArquivoInexistente(logger, resultado.ArquivoId); return []; }
        if (!Aplicar(resultado, modelo, clock)) { LogResultadoRepetido(logger, resultado.ArquivoId); return []; }
        await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        return modelo.DequeueDomainEvents();
    }

    private static bool Aplicar(ResultadoDaVerificacaoDeArquivo resultado, ModeloDeDocumento modelo, TimeProvider clock) =>
        resultado.Veredicto switch
        {
            VeredictoDaVerificacao.Verificado => modelo.RegistrarResultadoDaVerificacao(resultado.ArquivoId,
                resultado.TamanhoBytes!.Value, resultado.HashSha256!, clock.GetUtcNow(),
                modelo.Arquivos.First(a => a.Id == resultado.ArquivoId).ChaveDefinitivaPrevista),
            VeredictoDaVerificacao.Recusado => modelo.RegistrarResultadoDaVerificacao(resultado.ArquivoId,
                MotivosDeRecusaDoArquivo.DoContrato(resultado.Motivo)!.Value),
            _ => modelo.RegistrarResultadoDaVerificacao(resultado.ArquivoId),
        };

    [LoggerMessage(Level = LogLevel.Warning, Message = "Resultado da verificação do arquivo {ArquivoId} descartado: o arquivo não existe")]
    private static partial void LogArquivoInexistente(ILogger logger, Guid arquivoId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Resultado da verificação do arquivo {ArquivoId} ignorado: o arquivo não está em verificação")]
    private static partial void LogResultadoRepetido(ILogger logger, Guid arquivoId);
}
