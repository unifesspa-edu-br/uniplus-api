namespace Unifesspa.UniPlus.Selecao.Domain.Services;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed record SituacaoDaConsultaDaEdicao(
    SituacaoDaConsultaAoInep Situacao, bool UltimoEnvioDepoisDoEncerramento);

public static class ConsultaDoInepDaEdicao
{
    public static SituacaoDaConsultaDaEdicao Situar(ResumoDaEdicaoDoEnem resumo, JanelaDaInscricao? periodoDaInscricao)
    {
        ArgumentNullException.ThrowIfNull(resumo);
        ResumoDoUltimoEnvio? envio = resumo.UltimoEnvio;
        bool depoisDoEncerramento = envio is not null && periodoDaInscricao?.Encerrou(envio.GeradoEm) == true;
        SituacaoDaConsultaAoInep situacao = SituacaoDaConsultaAoInepRegra.Calcular(
            resumo.TotalDeInscricoes, depoisDoEncerramento, envio?.TotalDePartes ?? 0, resumo.PartesRecebidas);
        return new(situacao, depoisDoEncerramento);
    }
}
