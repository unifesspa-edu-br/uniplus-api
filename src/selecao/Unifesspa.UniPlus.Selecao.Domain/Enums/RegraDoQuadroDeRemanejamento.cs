namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

public enum RegraDoQuadroDeRemanejamento
{
    [CodigoDeContrato("QUADRO_REMANEJAMENTO_LEI_12711", "Lei 12.711", Descricao = "Segue a Lei 12.711.")]
    Lei12711 = 1,

    [CodigoDeContrato("QUADRO_REMANEJAMENTO_LEI_12711_COM_AMPLA_CONCORRENCIA_E_PESSOA_COM_DEFICIENCIA", "Lei 12.711 com ampla concorrência e pessoa com deficiência", Descricao = "Inclui ampla concorrência e pessoa com deficiência junto às cotas da Lei 12.711.")]
    Lei12711ComAmplaConcorrenciaEPessoaComDeficiencia = 2,

    [CodigoDeContrato("QUADRO_REMANEJAMENTO_COM_AMPLA_CONCORRENCIA_E_PESSOA_COM_DEFICIENCIA", "Ampla concorrência e pessoa com deficiência", Descricao = "Inclui ampla concorrência e pessoa com deficiência.")]
    ComAmplaConcorrenciaEPessoaComDeficiencia = 3,

    [CodigoDeContrato("QUADRO_REMANEJAMENTO_POR_ACRESCIMO_INDIGENA_E_QUILOMBOLA", "Vagas por acréscimo para indígenas e quilombolas", Descricao = "Inclui vagas por acréscimo para indígenas e quilombolas.")]
    PorAcrescimoIndigenaEQuilombola = 4,

    [CodigoDeContrato("QUADRO_REMANEJAMENTO_DO_CADASTRO_DAS_MODALIDADES", "Cadastro das modalidades", Descricao = "Segue os destinos registrados no cadastro das modalidades.")]
    DoCadastroDasModalidades = 5,

}
