namespace Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>O que impede calcular a classificação de um processo.</summary>
public static class CalculoDaClassificacaoErrorCodes
{
    public const string ItemSemDecisaoDeClassificacao = "uniplus.selecao.classificacao.item_sem_decisao_de_classificacao";
    public const string CalculoLocalNaoPrevisto = "uniplus.selecao.classificacao.calculo_local_nao_previsto";
    public const string RegraSemCalculo = "uniplus.selecao.classificacao.regra_sem_calculo";
    public const string HomologacaoDasInscricoesSemCalculo = "uniplus.selecao.classificacao.homologacao_das_inscricoes_sem_calculo";
    public const string ConflitoDoInepPendente = "uniplus.selecao.notas_do_enem.conflito_do_inep_pendente";
    public const string ConsultaDoInepIncompleta = "uniplus.selecao.notas_do_enem.consulta_do_inep_incompleta";
    public const string InscricaoSemModalidade = "uniplus.selecao.classificacao.inscricao_sem_modalidade";
    public const string NotaDaEtapaAusente = "uniplus.selecao.classificacao.nota_da_etapa_ausente";
    public const string NotaDivergeDosPesosVigentes = "uniplus.selecao.classificacao.nota_diverge_dos_pesos_vigentes";
    public const string DadoDeDesempateAusente = "uniplus.selecao.classificacao.dado_de_desempate_ausente";
    public const string LinhasDoInepEliminadas = "uniplus.selecao.notas_do_enem.linhas_do_inep_eliminadas";
    public const string CursoDaListaDeEsperaAusente = "uniplus.selecao.classificacao.curso_da_lista_de_espera_ausente";

    /// <summary>A presidência da banca de importação não confirmou o fim da importação, ou o que ela confirmou mudou depois.</summary>
    public const string ImportacaoDasNotasNaoConfirmada = "uniplus.selecao.notas_do_enem.importacao_das_notas_nao_confirmada";

    /// <summary>Há decisão de recurso sobre nota que ainda não foi processada.</summary>
    public const string CorrecaoDeRecursoPorAplicar = "uniplus.selecao.classificacao.correcao_de_recurso_por_aplicar";

    /// <summary>O cálculo pedido não existe ou é de outro item do edital.</summary>
    public const string CalculoNaoEncontrado = "uniplus.selecao.classificacao.calculo_nao_encontrado";

    /// <summary>A consulta de pendências sem causa, ou com causa que não existe.</summary>
    public const string CausaDaPendenciaInvalida = "uniplus.selecao.classificacao.causa_da_pendencia_invalida";

    /// <summary>O cálculo existe, mas o curso pedido não está nele.</summary>
    public const string CursoForaDoCalculo = "uniplus.selecao.classificacao.curso_fora_do_calculo";

    /// <summary>O curso está no cálculo, mas a inscrição pedida não está no curso, exista ela ou não.</summary>
    public const string PessoaNaoEncontradaNoCurso = "uniplus.selecao.classificacao.pessoa_nao_encontrada_no_curso";

    /// <summary>A consulta das pessoas de um curso filtrada por situação que não existe.</summary>
    public const string SituacaoNoCursoInvalida = "uniplus.selecao.classificacao.situacao_no_curso_invalida";
}
