namespace Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>Códigos do parecer da banca sobre a inscrição na homologação.</summary>
public static class ParecerDaInscricaoErrorCodes
{
    public const string FaseAnteriorNaoConcluida = "uniplus.selecao.parecer_da_inscricao.fase_anterior_nao_concluida";
    public const string InscricaoNaoDisponivel = "uniplus.selecao.parecer_da_inscricao.inscricao_nao_disponivel";
    public const string ResultadoDaDecisaoInvalido = "uniplus.selecao.parecer_da_inscricao.resultado_invalido";
    public const string TextoNaoAdmitidoNoDeferimento = "uniplus.selecao.parecer_da_inscricao.texto_nao_admitido_no_deferimento";
}
