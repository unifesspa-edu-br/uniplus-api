namespace Unifesspa.UniPlus.Configuracao.Domain.Errors;

/// <summary>Códigos de erro dos modelos de formulário (UNI-REQ-0144, ADR-0137).</summary>
public static class ModeloFormularioErrorCodes
{
    public const string DeclaracaoIncompleta = "ModeloFormulario.DeclaracaoIncompleta";
    public const string CodigoObrigatorio = "ModeloFormulario.CodigoObrigatorio";
    public const string CodigoFormatoInvalido = "ModeloFormulario.CodigoFormatoInvalido";
    public const string CodigoJaExiste = "ModeloFormulario.CodigoJaExiste";
    public const string NomeObrigatorio = "ModeloFormulario.NomeObrigatorio";
    public const string NomeTamanho = "ModeloFormulario.NomeTamanho";
    public const string DescricaoTamanho = "ModeloFormulario.DescricaoTamanho";
    public const string TipoProcessoCodigoFormatoInvalido = "ModeloFormulario.TipoProcessoCodigoFormatoInvalido";
    public const string CodigoDoConteudoFormatoInvalido = "ModeloFormulario.CodigoDoConteudoFormatoInvalido";
    public const string DadoConhecidoDepoisDaInscricao = "ModeloFormulario.DadoConhecidoDepoisDaInscricao";
    public const string PressupostoNaInscricao = "ModeloFormulario.PressupostoNaInscricao";
    public const string PressupostoRepetido = "ModeloFormulario.PressupostoRepetido";
    public const string PressupostoEmBranco = "ModeloFormulario.PressupostoEmBranco";
    public const string PressupostoTambemItem = "ModeloFormulario.PressupostoTambemItem";
    public const string NaoEncontrado = "ModeloFormulario.NaoEncontrado";
    public const string JaAtivo = "ModeloFormulario.JaAtivo";
    public const string JaDesativado = "ModeloFormulario.JaDesativado";
    public const string ConflitoDeConcorrencia = "ModeloFormulario.ConflitoDeConcorrencia";
    public const string TextoNaoGravavel = "ModeloFormulario.TextoNaoGravavel";
    public const string TipoProcessoCodigoEmBranco = "ModeloFormulario.TipoProcessoCodigoEmBranco";
    public const string TipoProcessoInexistente = "ModeloFormulario.TipoProcessoInexistente";
    public const string TermoVersaoNaoEncontrada = "ModeloFormulario.TermoVersaoNaoEncontrada";
    public const string ObrigatoriedadeInvalida = "ModeloFormulario.ObrigatoriedadeInvalida";
    public const string ConsequenciaDoDescumprimentoDesconhecida = "ModeloFormulario.ConsequenciaDoDescumprimentoDesconhecida";
    public const string AbrangenciaDesconhecida = "ModeloFormulario.AbrangenciaDesconhecida";
    public const string SituacaoDaBaseLegalDesconhecida = "ModeloFormulario.SituacaoDaBaseLegalDesconhecida";
    public const string EntradaMalformada = "ModeloFormulario.EntradaMalformada";

    /// <summary>Ocorrência de grupo simulada sem identidade própria no grupo.</summary>
    public const string OcorrenciaSimuladaInvalida = "ModeloFormulario.OcorrenciaSimuladaInvalida";

    /// <summary>Documento multiplicado pelas opções de um dado cujas opções o processo não declara.</summary>
    public const string ExigenciaPorOpcaoInvalida = "ModeloFormulario.ExigenciaPorOpcaoInvalida";
}
