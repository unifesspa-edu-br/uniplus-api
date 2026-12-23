namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

public static class PreenchimentoDasVagasErrorCodes
{
    public const string PreenchimentoNaoDeclarado = "uniplus.selecao.preenchimento_das_vagas.nao_declarado";
    public const string OrdemDeRemanejamentoAntigaNaoAceita = "uniplus.selecao.preenchimento_das_vagas.ordem_de_remanejamento_antiga_nao_aceita";
    public const string RegraDeOcupacaoObrigatoria = "uniplus.selecao.preenchimento_das_vagas.regra_de_ocupacao_obrigatoria";
    public const string RegraDoMomentoObrigatoria = "uniplus.selecao.preenchimento_das_vagas.regra_do_momento_obrigatoria";
    public const string AlocacaoNaoCombinaComOMomento = "uniplus.selecao.preenchimento_das_vagas.alocacao_nao_combina_com_o_momento";
    public const string RegraDoQuadroObrigatoria = "uniplus.selecao.preenchimento_das_vagas.regra_do_quadro_obrigatoria";
    public const string OrdemDeOcupacaoObrigatoria = "uniplus.selecao.preenchimento_das_vagas.ordem_de_ocupacao_obrigatoria";
    public const string QuadroDeRemanejamentoObrigatorio = "uniplus.selecao.preenchimento_das_vagas.quadro_de_remanejamento_obrigatorio";
    public const string CodigoDeModalidadeInvalido = "uniplus.selecao.preenchimento_das_vagas.codigo_de_modalidade_invalido";
    public const string ModalidadeRepetidaNaOrdem = "uniplus.selecao.preenchimento_das_vagas.modalidade_repetida_na_ordem";
    public const string LinhaRepetida = "uniplus.selecao.preenchimento_das_vagas.linha_repetida";
    public const string DestinoRepetido = "uniplus.selecao.preenchimento_das_vagas.destino_repetido";
    public const string DestinoIgualAModalidade = "uniplus.selecao.preenchimento_das_vagas.destino_igual_a_modalidade";
    public const string RegraNaoEncontrada = "uniplus.selecao.preenchimento_das_vagas.regra_nao_encontrada";
    public const string RegraDeTipoDiferente = "uniplus.selecao.preenchimento_das_vagas.regra_de_tipo_diferente";
    public const string OrdemDivergeDaRegra = "uniplus.selecao.preenchimento_das_vagas.ordem_diverge_da_regra";
    public const string LinhaDivergeDaRegra = "uniplus.selecao.preenchimento_das_vagas.linha_diverge_da_regra";
    public const string RegraDeConjuntoAbertoSemOfertaAberta = "uniplus.selecao.preenchimento_das_vagas.regra_de_conjunto_aberto_sem_oferta_aberta";
    public const string ModalidadeOfertadaSemPosicao = "uniplus.selecao.preenchimento_das_vagas.modalidade_ofertada_sem_posicao";
    public const string ModalidadeOfertadaSemLinha = "uniplus.selecao.preenchimento_das_vagas.modalidade_ofertada_sem_linha";
    public const string ModalidadeNaoOfertada = "uniplus.selecao.preenchimento_das_vagas.modalidade_nao_ofertada";
    public const string DestinoForaDoConjunto = "uniplus.selecao.preenchimento_das_vagas.destino_fora_do_conjunto";
    public const string LinhaDivergeDoCadastroDaModalidade = "uniplus.selecao.preenchimento_das_vagas.linha_diverge_do_cadastro_da_modalidade";
}
