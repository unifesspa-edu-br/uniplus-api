namespace Unifesspa.UniPlus.Selecao.Domain.Services;

using Unifesspa.UniPlus.Selecao.Domain.Enums;

public static class SituacaoDaConsultaAoInepRegra
{
    public static SituacaoDaConsultaAoInep Calcular(int totalDeInscricoes, bool ultimoEnvioGeradoDepoisDoEncerramento, int totalDePartesDoUltimoEnvio, int partesRecebidas)
    {
        if (totalDeInscricoes == 0)
        {
            return SituacaoDaConsultaAoInep.NaoExigida;
        }
        if (!ultimoEnvioGeradoDepoisDoEncerramento || totalDePartesDoUltimoEnvio == 0)
        {
            return SituacaoDaConsultaAoInep.PorFazer;
        }
        return partesRecebidas >= totalDePartesDoUltimoEnvio
            ? SituacaoDaConsultaAoInep.Concluida : SituacaoDaConsultaAoInep.RetornoAguardado;
    }
}
