namespace Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDaInscricao;

using Domain.Entities;
using Domain.Enums;
using Domain.Interfaces;

using Microsoft.Extensions.Logging;

using Services;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Verificador.Contratos;

/// <summary>
/// Registra o resultado da fila de resultados (ADR-0146). A fila entrega ao menos uma vez, então o arquivo que já
/// saiu de "em verificação" não é tocado. O veredicto "não definido" é erro. O "verificado" que não confere com o
/// declarado é recusado por falha fechada, porque deixá-lo em verificação o republicaria para sempre.
/// </summary>
public static partial class RegistrarResultadoDaVerificacaoDoArquivoHandler
{
    public static async Task Handle(ResultadoDaVerificacaoDeArquivo resultado,
        IDocumentoDaInscricaoRepository documentoRepository, IUnitOfWork unitOfWork, TimeProvider clock,
        ILogger logger, CancellationToken cancellationToken)
    {
        ValidarDependencias(resultado, documentoRepository, unitOfWork, clock, logger);
        Validar(resultado);

        // Perder a transição significa que outro resultado acabou de gravar o arquivo. Reaplicar sobre o que ficou
        // gravado mantém a limpeza do objeto promovido quando o vencedor foi uma recusa ou um pedido de reenvio.
        if (!await TentarRegistrarAsync(resultado, documentoRepository, unitOfWork, clock, logger, cancellationToken).ConfigureAwait(false))
        {
            unitOfWork.DescartarAlteracoesNaoSalvas();
            await TentarRegistrarAsync(resultado, documentoRepository, unitOfWork, clock, logger, cancellationToken).ConfigureAwait(false);
        }
    }

    private static void ValidarDependencias(ResultadoDaVerificacaoDeArquivo resultado,
        IDocumentoDaInscricaoRepository documentoRepository, IUnitOfWork unitOfWork, TimeProvider clock, ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(resultado);
        ArgumentNullException.ThrowIfNull(documentoRepository);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(logger);
    }

    private static async Task<bool> TentarRegistrarAsync(ResultadoDaVerificacaoDeArquivo resultado,
        IDocumentoDaInscricaoRepository documentoRepository, IUnitOfWork unitOfWork, TimeProvider clock,
        ILogger logger, CancellationToken cancellationToken)
    {
        ArquivoDaApresentacao? arquivo = await documentoRepository.ObterArquivoAsync(resultado.ArquivoId, cancellationToken).ConfigureAwait(false);
        (bool alterou, bool promovidoSemDono) = AplicarOuRegistrarAusencia(resultado, arquivo, logger);
        await AgendarLimpezaSeNecessariaAsync(resultado, promovidoSemDono, documentoRepository, clock, cancellationToken).ConfigureAwait(false);
        return await ConcluirAsync(resultado, arquivo, alterou, promovidoSemDono, documentoRepository, unitOfWork, cancellationToken)
            .ConfigureAwait(false);
    }

    private static async Task AgendarLimpezaSeNecessariaAsync(ResultadoDaVerificacaoDeArquivo resultado,
        bool promovidoSemDono, IDocumentoDaInscricaoRepository repository, TimeProvider clock, CancellationToken cancellationToken)
    {
        if (promovidoSemDono)
        {
            await repository.AgendarLimpezaAsync(ArquivoDaApresentacao.ChaveDefinitivaDe(resultado.ArquivoId),
                clock.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        }
    }

    private static (bool Alterou, bool PromovidoSemDono) AplicarOuRegistrarAusencia(ResultadoDaVerificacaoDeArquivo resultado,
        ArquivoDaApresentacao? arquivo, ILogger logger)
    {
        if (arquivo is null)
        {
            return RegistrarAusencia(resultado, logger);
        }

        (bool alterou, bool promovidoSemDono) = Aplicar(resultado, arquivo, logger);
        if (!alterou && !promovidoSemDono)
        {
            LogResultadoRepetido(logger, resultado.ArquivoId, arquivo.Situacao);
        }
        return (alterou, promovidoSemDono);
    }

    private static (bool Alterou, bool PromovidoSemDono) RegistrarAusencia(ResultadoDaVerificacaoDeArquivo resultado, ILogger logger)
    {
        LogArquivoInexistente(logger, resultado.ArquivoId);
        return (false, resultado.Veredicto == VeredictoDaVerificacao.Verificado);
    }

    private static async Task<bool> ConcluirAsync(ResultadoDaVerificacaoDeArquivo resultado, ArquivoDaApresentacao? arquivo,
        bool alterou, bool promovidoSemDono, IDocumentoDaInscricaoRepository repository, IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        if (!alterou && !promovidoSemDono)
        {
            return true;
        }
        if (alterou && !await repository.TentarConcluirVerificacaoAsync(resultado.ArquivoId, arquivo!.Situacao, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }
        await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    // O verificador promoveu o arquivo ao bucket definitivo, mas ele não é mais do candidato — foi removido, ou já
    // terminou recusado ou a reenviar —, ou o resultado dele não confere: sem remover a chave, o objeto com dado do
    // candidato ficaria órfão no bucket.
    private static (bool Alterou, bool PromovidoSemDono) Aplicar(
        ResultadoDaVerificacaoDeArquivo resultado, ArquivoDaApresentacao arquivo, ILogger logger)
    {
        return resultado.Veredicto switch
        {
            VeredictoDaVerificacao.Verificado => AplicarVerificado(resultado, arquivo, logger),
            VeredictoDaVerificacao.Recusado => (arquivo.RegistrarRecusa(MotivosDeRecusaDoArquivo.DoContrato(resultado.Motivo)!.Value), false),
            _ => (arquivo.PedirReenvio(), false),
        };
    }

    private static (bool Alterou, bool PromovidoSemDono) AplicarVerificado(
        ResultadoDaVerificacaoDeArquivo resultado, ArquivoDaApresentacao arquivo, ILogger logger)
    {
        if (arquivo.Situacao is SituacaoDoArquivoDoCandidato.Recusado or SituacaoDoArquivoDoCandidato.ReenvioNecessario)
        {
            return (false, true);
        }

        return AplicarVerificadoEmArquivoExistente(resultado, arquivo, logger);
    }

    private static (bool Alterou, bool PromovidoSemDono) AplicarVerificadoEmArquivoExistente(
        ResultadoDaVerificacaoDeArquivo resultado, ArquivoDaApresentacao arquivo, ILogger logger)
    {
        long tamanho = resultado.TamanhoBytes!.Value;
        FormatoPermitido formato = FormatosDoArquivoDoCandidato.DoContrato(resultado.Formato)!.Value;
        if (arquivo.Situacao == SituacaoDoArquivoDoCandidato.EmVerificacao
            && arquivo.DivergenciaDoVerificado(tamanho, resultado.HashSha256!, formato) is { } divergencia)
        {
            LogResultadoDivergente(logger, resultado.ArquivoId, divergencia);
            return (arquivo.RegistrarRecusa(MotivoDeRecusaDoArquivo.NaoPassouNaVerificacaoDeSeguranca), true);
        }

        return (arquivo.RegistrarVerificado(tamanho, resultado.HashSha256!, formato), false);
    }

    // Antes de buscar o arquivo: o resultado malformado é defeito do contrato, com ou sem registro.
    private static void Validar(ResultadoDaVerificacaoDeArquivo resultado)
    {
        switch (resultado.Veredicto)
        {
            case VeredictoDaVerificacao.Verificado:
                ValidarVerificado(resultado);
                break;
            case VeredictoDaVerificacao.Recusado:
                ValidarRecusado(resultado);
                break;
            default:
                ValidarReenvio(resultado);
                break;
        }
    }

    private static void ValidarReenvio(ResultadoDaVerificacaoDeArquivo resultado)
    {
        if (resultado.Veredicto != VeredictoDaVerificacao.ReenvioNecessario)
        {
            throw new ResultadoDaVerificacaoInvalidoException(
                $"O resultado do arquivo {resultado.ArquivoId} traz o veredicto {resultado.Veredicto}, que não é um veredicto.");
        }
    }

    private static void ValidarVerificado(ResultadoDaVerificacaoDeArquivo resultado)
    {
        if (resultado.TamanhoBytes is null || string.IsNullOrWhiteSpace(resultado.HashSha256)
            || FormatosDoArquivoDoCandidato.DoContrato(resultado.Formato) is null)
        {
            throw new ResultadoDaVerificacaoInvalidoException(
                $"O resultado \"verificado\" do arquivo {resultado.ArquivoId} não traz o tamanho, o SHA-256 e o formato.");
        }
    }

    private static void ValidarRecusado(ResultadoDaVerificacaoDeArquivo resultado)
    {
        if (MotivosDeRecusaDoArquivo.DoContrato(resultado.Motivo) is null)
        {
            throw new ResultadoDaVerificacaoInvalidoException(
                $"O resultado \"recusado\" do arquivo {resultado.ArquivoId} não traz um motivo ({resultado.Motivo}).");
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Resultado da verificação do arquivo {ArquivoId} descartado: o arquivo não existe mais")]
    private static partial void LogArquivoInexistente(ILogger logger, Guid arquivoId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Resultado da verificação do arquivo {ArquivoId} ignorado: o arquivo já está {Situacao}")]
    private static partial void LogResultadoRepetido(ILogger logger, Guid arquivoId, SituacaoDoArquivoDoCandidato situacao);

    [LoggerMessage(Level = LogLevel.Error, Message = "O resultado \"verificado\" do arquivo {ArquivoId} diverge do declarado ({Divergencia}); recusado por falha fechada")]
    private static partial void LogResultadoDivergente(ILogger logger, Guid arquivoId, string divergencia);
}
