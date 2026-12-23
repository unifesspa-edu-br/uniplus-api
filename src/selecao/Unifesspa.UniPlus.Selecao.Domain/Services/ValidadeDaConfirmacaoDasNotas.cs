namespace Unifesspa.UniPlus.Selecao.Domain.Services;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Se uma confirmação de que a importação das notas terminou ainda vale. O que ocorreu no mesmo instante da confirmação não a invalida,
/// porque ela e os demais registros são gravados sob travas que esperam uma pela outra, e portanto já tinha sido visto.
/// </summary>
public static class ValidadeDaConfirmacaoDasNotas
{
    /// <summary>O primeiro motivo de a confirmação não valer; nulo quando ela vale.</summary>
    public static MotivoDaConfirmacaoSemValor? MotivoDeNaoValer(
        ConfirmacaoDaImportacaoDasNotas confirmacao, DadosAtuaisDaImportacaoDasNotas atuais)
    {
        ArgumentNullException.ThrowIfNull(confirmacao);
        ArgumentNullException.ThrowIfNull(atuais);
        DateTimeOffset confirmadaEm = confirmacao.ConfirmadaEm;
        if (atuais.UltimoArquivoRecebidoEm > confirmadaEm)
            return MotivoDaConfirmacaoSemValor.ArquivoRecebidoDepois;
        if (atuais.UltimoConflitoDecididoEm > confirmadaEm)
            return MotivoDaConfirmacaoSemValor.ConflitoDecididoDepois;
        if (atuais.UltimoEnvioGeradoEm > confirmadaEm)
            return MotivoDaConfirmacaoSemValor.EnvioGeradoDepois;
        // Um fim posterior à confirmação só existe se as inscrições foram reabertas, mesmo que o novo período já tenha terminado.
        return atuais.FimDasInscricoes > confirmadaEm ? MotivoDaConfirmacaoSemValor.InscricoesReabertas : null;
    }
}
