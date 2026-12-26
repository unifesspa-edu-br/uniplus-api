namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>
/// O que aconteceu com o arquivo do recurso, lido do registro dele a cada consulta. Não faz parte da versão gravada, porque a verificação
/// pode terminar depois dela, e até depois do prazo.
/// </summary>
internal static class SituacaoDoArquivoNoRecurso
{
    private const string RecursoContinuaValendo = "Seu recurso continua valendo.";

    private static DomainError Recusado { get; } = new(
        DocumentoDaInscricaoErrorCodes.ArquivoNaoVerificado, "Este arquivo foi recusado na verificação e não pode ser aberto.");

    private static DomainError NaoRecebido { get; } = new(
        DocumentoDaInscricaoErrorCodes.ArquivoNaoVerificado, "Este arquivo não foi recebido, e não há o que abrir.");

    /// <summary>A situação para exibir. O nome padrão do arquivo não recebido pede novo envio, que o fim do prazo não aceita.</summary>
    internal static CodigoComRotulo<SituacaoDoArquivoDoCandidato> De(ArquivoDaApresentacao arquivo) => ResultadoDaVerificacao(arquivo) switch
    {
        SituacaoDoArquivoDoCandidato.ReenvioNecessario => CodigoComRotulo<SituacaoDoArquivoDoCandidato>.De(
            SituacaoDoArquivoDoCandidato.ReenvioNecessario, "Não recebido"),
        SituacaoDoArquivoDoCandidato resultado => CodigoComRotulo<SituacaoDoArquivoDoCandidato>.De(resultado),
    };

    /// <summary>
    /// O que dizer à pessoa; nulo quando o arquivo passou na verificação. Só orienta a enviar de novo quem ainda pode: com o prazo
    /// encerrado, ou com o arquivo já retirado, a mensagem conta apenas o que aconteceu.
    /// </summary>
    internal static string? Mensagem(ArquivoDaApresentacao arquivo, PrazoDeRecurso prazo, DateTimeOffset agora) =>
        prazo.Periodo.Admite(agora) && arquivo.Situacao != SituacaoDoArquivoDoCandidato.Retirado
            ? arquivo.MensagemAoCandidato
            : ResultadoDaVerificacao(arquivo) switch
            {
                SituacaoDoArquivoDoCandidato.EmVerificacao => MensagensDaVerificacaoDoArquivo.EmVerificacao,
                SituacaoDoArquivoDoCandidato.Recusado => $"{MotivoDaRecusa(arquivo)} {RecursoContinuaValendo}",
                SituacaoDoArquivoDoCandidato.ReenvioNecessario => $"{MensagensDaVerificacaoDoArquivo.NaoRecebido} {RecursoContinuaValendo}",
                _ => null,
            };

    /// <summary>Por que o arquivo sem conteúdo guardado não abre. Só vale a pena esperar pelo que ainda está em verificação.</summary>
    internal static DomainError RecusaDaAbertura(ArquivoDaApresentacao arquivo) => ResultadoDaVerificacao(arquivo) switch
    {
        SituacaoDoArquivoDoCandidato.Recusado => Recusado,
        SituacaoDoArquivoDoCandidato.ReenvioNecessario => NaoRecebido,
        _ => ArquivoDaApresentacao.NaoVerificado,
    };

    // O retirado perde a situação que tinha, mas o registro dele conserva a chave definitiva do verificado e o motivo do recusado.
    private static SituacaoDoArquivoDoCandidato ResultadoDaVerificacao(ArquivoDaApresentacao arquivo) => arquivo switch
    {
        { Situacao: not SituacaoDoArquivoDoCandidato.Retirado } => arquivo.Situacao,
        { ChaveDefinitiva: not null } => SituacaoDoArquivoDoCandidato.Verificado,
        { MotivoDaRecusa: not null } => SituacaoDoArquivoDoCandidato.Recusado,
        _ => SituacaoDoArquivoDoCandidato.ReenvioNecessario,
    };

    private static string MotivoDaRecusa(ArquivoDaApresentacao arquivo) =>
        MensagensDaVerificacaoDoArquivo.ExplicacaoDaRecusa(arquivo.MotivoDaRecusa, arquivo.Formato.Codigo(), arquivo.TamanhoMaximoBytes);
}
