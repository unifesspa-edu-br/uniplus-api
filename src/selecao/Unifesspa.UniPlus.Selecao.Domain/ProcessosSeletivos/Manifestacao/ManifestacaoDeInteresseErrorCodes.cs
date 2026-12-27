namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Manifestacao;

public static class ManifestacaoDeInteresseErrorCodes
{
    /// <summary>O código informado para a manifestação de interesse não é um dos dois que o sistema oferece.</summary>
    public const string CodigoDesconhecido = "ManifestacaoDeInteresse.CodigoDesconhecido";

    /// <summary>A configuração publicada do processo não prevê manifestação de interesse.</summary>
    public const string NaoPrevista = "uniplus.selecao.manifestacao_de_interesse.nao_prevista";

    /// <summary>A fase em que se quer definir o prazo não é organizada em chamadas.</summary>
    public const string FaseSemChamadas = "uniplus.selecao.manifestacao_de_interesse.fase_sem_chamadas";

    /// <summary>O processo pede a manifestação uma só vez, e a chamada informada não é a 1ª.</summary>
    public const string ChamadaNaoAdmitida = "uniplus.selecao.manifestacao_de_interesse.chamada_nao_admitida";

    /// <summary>Nenhum prazo de manifestação foi definido no processo.</summary>
    public const string PrazoNaoDefinido = "uniplus.selecao.manifestacao_de_interesse.prazo_nao_definido";

    /// <summary>A chamada consultada pela equipe ainda não tem prazo definido.</summary>
    public const string PrazoNaoEncontrado = "uniplus.selecao.manifestacao_de_interesse.prazo_nao_encontrado";

    /// <summary>Quem já foi convocado não confirma no processo que pede a manifestação uma só vez.</summary>
    public const string InscricaoJaConvocada = "uniplus.selecao.manifestacao_de_interesse.inscricao_ja_convocada";

    /// <summary>A confirmação chegou antes do início do prazo.</summary>
    public const string PrazoAindaNaoAberto = "uniplus.selecao.manifestacao_de_interesse.prazo_ainda_nao_aberto";

    /// <summary>A confirmação chegou depois do fim do prazo.</summary>
    public const string PrazoEncerrado = "uniplus.selecao.manifestacao_de_interesse.prazo_encerrado";

    /// <summary>O fim informado para o prazo não é posterior ao início.</summary>
    public const string PrazoComFimNaoPosterior = "uniplus.selecao.manifestacao_de_interesse.prazo_com_fim_nao_posterior";

    /// <summary>O prazo já começou, e a alteração muda o início ou antecipa o fim.</summary>
    public const string PrazoIniciadoSoPodeSerAdiado = "uniplus.selecao.manifestacao_de_interesse.prazo_iniciado_so_pode_ser_adiado";
}
