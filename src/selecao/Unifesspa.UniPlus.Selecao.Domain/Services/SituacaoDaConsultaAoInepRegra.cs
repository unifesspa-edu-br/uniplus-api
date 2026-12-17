namespace Unifesspa.UniPlus.Selecao.Domain.Services;

using Unifesspa.UniPlus.Selecao.Domain.Enums;

public static class SituacaoDaConsultaAoInepRegra
{
    public static SituacaoDaConsultaAoInep Calcular(int totalDeInscricoes, DateTimeOffset? encerramentoDasInscricoes,
        DateTimeOffset? geradoEmDoUltimoEnvio, int totalDePartesDoUltimoEnvio, int partesRecebidas)
    {
        if (totalDeInscricoes == 0)
        {
            return SituacaoDaConsultaAoInep.NaoExigida;
        }
        if (encerramentoDasInscricoes is null || geradoEmDoUltimoEnvio is null
            || geradoEmDoUltimoEnvio <= encerramentoDasInscricoes || totalDePartesDoUltimoEnvio == 0)
        {
            return SituacaoDaConsultaAoInep.PorFazer;
        }
        return partesRecebidas >= totalDePartesDoUltimoEnvio
            ? SituacaoDaConsultaAoInep.Concluida : SituacaoDaConsultaAoInep.RetornoAguardado;
    }
}
