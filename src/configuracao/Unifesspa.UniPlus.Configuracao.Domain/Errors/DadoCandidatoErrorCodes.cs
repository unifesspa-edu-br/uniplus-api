namespace Unifesspa.UniPlus.Configuracao.Domain.Errors;

using Unifesspa.UniPlus.Regras.Enums;

/// <summary>
/// Códigos de erro de domínio do <see cref="Entities.DadoCandidato"/> — o catálogo
/// <c>dados_do_candidato</c> (UNI-REQ-0077), prefixados por <c>DadoCandidato.</c>.
/// Mapeados para status HTTP em <c>ConfiguracaoDomainErrorRegistration</c>:
/// <list type="bullet">
///   <item><description><see cref="NaoEncontrado"/> → 404 Not Found</description></item>
///   <item><description>demais → 422 Unprocessable Entity</description></item>
/// </list>
/// </summary>
public static class DadoCandidatoErrorCodes
{
    public const string FiltroDeOrigemInvalida = "DadoCandidato.FiltroDeOrigemInvalida";
    public const string CodigoObrigatorio = "DadoCandidato.CodigoObrigatorio";
    public const string CodigoFormatoInvalido = "DadoCandidato.CodigoFormatoInvalido";
    public const string NomeObrigatorio = "DadoCandidato.NomeObrigatorio";
    public const string NomeTamanho = "DadoCandidato.NomeTamanho";
    public const string DescricaoObrigatoria = "DadoCandidato.DescricaoObrigatoria";
    public const string DescricaoTamanho = "DadoCandidato.DescricaoTamanho";
    public const string ComponenteExibicaoInvalido = "DadoCandidato.ComponenteExibicaoInvalido";
    public const string DominioObrigatorio = "DadoCandidato.DominioObrigatorio";
    public const string DominioInvalido = "DadoCandidato.DominioInvalido";
    public const string CardinalidadeObrigatoria = "DadoCandidato.CardinalidadeObrigatoria";
    public const string CardinalidadeInvalida = "DadoCandidato.CardinalidadeInvalida";
    public const string FonteValoresObrigatoria = "DadoCandidato.FonteValoresObrigatoria";
    public const string FonteValoresInvalida = "DadoCandidato.FonteValoresInvalida";
    public const string FonteValoresForaDeCategorico = "DadoCandidato.FonteValoresForaDeCategorico";
    public const string VariosValoresForaDeOpcao = "DadoCandidato.VariosValoresForaDeOpcao";
    public const string EscopoObrigatorio = "DadoCandidato.EscopoObrigatorio";
    public const string EscopoInvalido = "DadoCandidato.EscopoInvalido";
    public const string FormatoObrigatorio = "DadoCandidato.FormatoObrigatorio";
    public const string FormatoInvalido = "DadoCandidato.FormatoInvalido";
    public const string FormatoForaDeTexto = "DadoCandidato.FormatoForaDeTexto";

    /// <summary>
    /// Texto exige pessoal, identificador ou sensível; data e endereço exigem pessoal ou
    /// sensível; os demais domínios recusam identificador (ADR-0136).
    /// </summary>
    public const string ClassificacaoAbaixoDoMinimoDoDominio = "DadoCandidato.ClassificacaoAbaixoDoMinimoDoDominio";
    public const string ClassificacaoProtecaoObrigatoria = "DadoCandidato.ClassificacaoProtecaoObrigatoria";
    public const string ClassificacaoProtecaoInvalida = "DadoCandidato.ClassificacaoProtecaoInvalida";
    public const string FinalidadeTratamentoObrigatoria = "DadoCandidato.FinalidadeTratamentoObrigatoria";
    public const string FinalidadeTratamentoTamanho = "DadoCandidato.FinalidadeTratamentoTamanho";
    public const string HipoteseLegalObrigatoria = "DadoCandidato.HipoteseLegalObrigatoria";
    public const string HipoteseLegalInvalida = "DadoCandidato.HipoteseLegalInvalida";

    /// <summary>Hipótese do art. 7º em dado sensível, ou do art. 11 em dado não sensível.</summary>
    public const string HipoteseLegalIncompativelComClassificacao = "DadoCandidato.HipoteseLegalIncompativelComClassificacao";

    /// <summary>
    /// Alteração que toca a definição do dado de sistema — código, domínio, cardinalidade, origem, fonte e
    /// formato, valores, regras padrão, ponto de resolução, escopo ou ativação —, travada porque o sistema a
    /// calcula ou lê. Só o nome, a descrição, o componente de exibição e a proteção de dados se editam.
    /// </summary>
    public const string DefinicaoDoDadoDeSistemaTravada = "DadoCandidato.DefinicaoDoDadoDeSistemaTravada";

    /// <summary>Dado do administrador com vínculo de atributo do candidato ou de integração.</summary>
    public const string VinculoExclusivoDeDadoDeSistema = "DadoCandidato.VinculoExclusivoDeDadoDeSistema";

    public const string JaAtivo = "DadoCandidato.JaAtivo";
    public const string JaDesativado = "DadoCandidato.JaDesativado";

    /// <summary>Fase em que o valor do dado fica conhecido (ADR-0116) ausente.</summary>
    public const string PontoResolucaoObrigatorio = "DadoCandidato.PontoResolucaoObrigatorio";

    /// <summary>Ponto de resolução fora do conjunto canônico de fases (<c>TipoFaseCatalogo</c>).</summary>
    public const string PontoResolucaoInvalido = "DadoCandidato.PontoResolucaoInvalido";

    /// <summary>Referência de onde/como o valor do dado é produzido (ADR-0116) ausente.</summary>
    public const string BindingObrigatorio = "DadoCandidato.BindingObrigatorio";

    /// <summary>Binding fora do formato fechado <c>"{PREFIXO}:{REFERENCIA}"</c>.</summary>
    public const string BindingFormatoInvalido = "DadoCandidato.BindingFormatoInvalido";

    /// <summary>Prefixo do binding incoerente com a <see cref="Enums.OrigemDado"/> declarada.</summary>
    public const string BindingPrefixoIncoerenteComOrigem = "DadoCandidato.BindingPrefixoIncoerenteComOrigem";

    /// <summary>Binding <c>REGRA_DE_CALCULO:</c> cuja referência não é o código do próprio dado.</summary>
    public const string BindingReferenciaRegraIncoerente = "DadoCandidato.BindingReferenciaRegraIncoerente";

    public const string NaoEncontrado = "DadoCandidato.NaoEncontrado";

    /// <summary>Código já usado por outro dado, ativo ou desativado: o código nunca é reutilizado.</summary>
    public const string CodigoJaExiste = "DadoCandidato.CodigoJaExiste";

    /// <summary>O dado foi alterado por outra escrita concorrente.</summary>
    public const string ConflitoDeConcorrencia = "DadoCandidato.ConflitoDeConcorrencia";

    /// <summary>Dado derivado por regra fora dos domínios booleano e categórico.</summary>
    public const string DerivadoPorRegraSoBooleanoOuCategorico = "DadoCandidato.DerivadoPorRegraSoBooleanoOuCategorico";

    /// <summary>Regras padrão pedidas para dado que não é derivado por regra.</summary>
    public const string RegrasPadraoSoEmDerivadoPorRegra = "DadoCandidato.RegrasPadraoSoEmDerivadoPorRegra";

    /// <summary>Regra padrão cita dado que o predicado não avalia (texto, data, endereço, membro de grupo, categórico sem valores).</summary>
    public const string RegraCitaDadoNaoCitavel = "DadoCandidato.RegraCitaDadoNaoCitavel";

    /// <summary>Regra padrão passa a citar dado desativado.</summary>
    public const string RegraCitaDadoDesativado = "DadoCandidato.RegraCitaDadoDesativado";

    /// <summary>Regra padrão passa a citar ou contribuir valor desativado.</summary>
    public const string RegraCitaValorDesativado = "DadoCandidato.RegraCitaValorDesativado";

    /// <summary>Derivado com proteção de dados mais fraca que a de um dado que ele cita.</summary>
    public const string ClassificacaoAbaixoDaDependencia = "DadoCandidato.ClassificacaoAbaixoDaDependencia";

    /// <summary>Derivado resolve em fase anterior à de um dado que ele cita.</summary>
    public const string PontoResolucaoAnteriorADependencia = "DadoCandidato.PontoResolucaoAnteriorADependencia";

    /// <summary>Agregado sobre dado de membro que não está no catálogo.</summary>
    public const string AgregadoSemDadoDeMembro = "DadoCandidato.AgregadoSemDadoDeMembro";

    /// <summary>Agregado sobre dado que não é declarado de membro de grupo repetível.</summary>
    public const string AgregadoSobreDadoQueNaoEhCampoDeGrupo = "DadoCandidato.AgregadoSobreDadoQueNaoEhCampoDeGrupo";

    /// <summary>Agregado sobre dado de membro de domínio que não agrega (só booleano e categórico agregam).</summary>
    public const string AgregadoSobreDominioQueNaoAgrega = "DadoCandidato.AgregadoSobreDominioQueNaoAgrega";

    /// <summary>Valor acrescentado ao agregado, cujos valores são os do dado de membro.</summary>
    public const string AgregadoNaoTemValoresProprios = "DadoCandidato.AgregadoNaoTemValoresProprios";

    /// <summary>Regras padrão fecham ciclo entre derivados do catálogo.</summary>
    public const string CicloEntreDerivados = "DadoCandidato.CicloEntreDerivados";

    /// <summary>Lista de regras padrão, regra ou condição nula na entrada.</summary>
    public const string RegraPadraoMalformada = "DadoCandidato.RegraPadraoMalformada";

    /// <summary>Eixo informado na alteração da definição de um tipo de dado que não o aceita.</summary>
    public const string EixoNaoEditavelNoTipoDoDado = "DadoCandidato.EixoNaoEditavelNoTipoDoDado";

    /// <summary>Domínio novo que não comporta os valores já cadastrados no dado.</summary>
    public const string DominioNaoComportaOsValores = "DadoCandidato.DominioNaoComportaOsValores";

    /// <summary>Fonte nova que não comporta os valores já cadastrados no dado (só a global os tem no catálogo).</summary>
    public const string FonteNaoComportaOsValores = "DadoCandidato.FonteNaoComportaOsValores";

    /// <summary>A alteração da definição deixaria de valer a regra padrão de outro derivado.</summary>
    public const string AlteracaoQuebraRegraPadraoDeOutroDado = "DadoCandidato.AlteracaoQuebraRegraPadraoDeOutroDado";

    /// <summary>A alteração da definição deixaria de valer o agregado que aponta o dado como membro.</summary>
    public const string AlteracaoQuebraAgregadoDoDado = "DadoCandidato.AlteracaoQuebraAgregadoDoDado";

    /// <summary>A alteração da definição deixaria de valer item ou regra de um modelo de formulário.</summary>
    public const string AlteracaoQuebraModeloDeFormulario = "DadoCandidato.AlteracaoQuebraModeloDeFormulario";

    /// <summary>A alteração da definição deixaria de valer a regra de aplicabilidade de uma modalidade.</summary>
    public const string AlteracaoQuebraRegraDeAplicabilidade = "DadoCandidato.AlteracaoQuebraRegraDeAplicabilidade";
}
