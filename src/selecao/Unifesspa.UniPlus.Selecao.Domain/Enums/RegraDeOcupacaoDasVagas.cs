namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

public enum RegraDeOcupacaoDasVagas
{
    [CodigoDeContrato("OCUPACAO_LEI_12711", "Lei 12.711", Descricao = "Segue a Lei 12.711.")]
    Lei12711 = 1,

    [CodigoDeContrato("OCUPACAO_LEI_12711_COM_AMPLA_CONCORRENCIA_E_PESSOA_COM_DEFICIENCIA", "Lei 12.711 com ampla concorrência e pessoa com deficiência", Descricao = "Inclui ampla concorrência e pessoa com deficiência junto às cotas da Lei 12.711.")]
    Lei12711ComAmplaConcorrenciaEPessoaComDeficiencia = 2,

    [CodigoDeContrato("OCUPACAO_COM_AMPLA_CONCORRENCIA_E_PESSOA_COM_DEFICIENCIA", "Ampla concorrência e pessoa com deficiência", Descricao = "Inclui ampla concorrência e pessoa com deficiência.")]
    ComAmplaConcorrenciaEPessoaComDeficiencia = 3,

    [CodigoDeContrato("OCUPACAO_POR_ACRESCIMO_INDIGENA_E_QUILOMBOLA", "Vagas por acréscimo para indígenas e quilombolas", Descricao = "Inclui vagas por acréscimo para indígenas e quilombolas.")]
    PorAcrescimoIndigenaEQuilombola = 4,

    [CodigoDeContrato("OCUPACAO_NA_ORDEM_DECLARADA", "Ordem declarada", Descricao = "Segue a ordem declarada pelo processo.")]
    NaOrdemDeclarada = 5,

}
