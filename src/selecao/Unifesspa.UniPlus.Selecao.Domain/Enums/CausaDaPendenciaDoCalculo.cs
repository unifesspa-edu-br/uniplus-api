namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Por que uma inscrição impede o cálculo da classificação, na ordem em que as causas são informadas.</summary>
public enum CausaDaPendenciaDoCalculo
{
    [CodigoDeContrato("CONFLITO_DO_INEP", "Conflito do INEP sem decisão", Descricao = "O INEP devolveu linhas diferentes para a mesma pessoa, e a banca ainda não decidiu qual vale.")]
    ConflitoDoInep = 1,

    [CodigoDeContrato("CONSULTA_AO_INEP_INCOMPLETA", "Consulta ao INEP incompleta", Descricao = "A consulta ao INEP que alcança a inscrição ainda não foi gerada ou não foi toda respondida.")]
    ConsultaAoInepIncompleta = 2,

    [CodigoDeContrato("SEM_MODALIDADE", "Sem modalidade de concorrência", Descricao = "A inscrição não tem modalidade de concorrência em um curso escolhido.")]
    SemModalidade = 3,

    [CodigoDeContrato("NOTA_AUSENTE", "Nota ausente", Descricao = "A inscrição não tem nota em um curso escolhido, e nenhuma regra do edital a elimina por isso.")]
    NotaAusente = 4,

    [CodigoDeContrato("NOTA_DIVERGENTE", "Nota diferente dos pesos atuais", Descricao = "A nota gravada não corresponde aos pesos que a versão vigente do edital dá ao curso.")]
    NotaDivergente = 5,

    [CodigoDeContrato("DADO_DE_DESEMPATE_AUSENTE", "Dado de desempate ausente", Descricao = "Há empate, e falta o dado que o critério de desempate compara.")]
    DadoDeDesempateAusente = 6,

    [CodigoDeContrato("LINHAS_DO_INEP_ELIMINADAS", "Linhas do INEP todas eliminadas", Descricao = "O INEP devolveu linhas diferentes para a mesma pessoa, e todas são eliminadas neste curso pelas regras do edital. O sistema ainda não calcula este caso.")]
    LinhasDoInepEliminadas = 7,

    [CodigoDeContrato("SEM_CURSO_DA_LISTA_DE_ESPERA", "Sem curso da lista de espera", Descricao = "A pessoa ficou sem vaga, e a inscrição não indica em qual curso ela fica na lista de espera.")]
    SemCursoDaListaDeEspera = 8,
}
