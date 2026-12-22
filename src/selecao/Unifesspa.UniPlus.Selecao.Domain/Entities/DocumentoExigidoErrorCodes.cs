namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>Códigos de recusa da exigência quanto à fase e ao formulário em que o documento é coletado, inclusive pelo gatilho.</summary>
public static class DocumentoExigidoErrorCodes
{
    public const string DadoNaoColetadoPeloProcesso = "PredicadoDnf.DadoNaoColetadoPeloProcesso";
    public const string DadoDeFormularioNaoAlcancado = "DocumentoExigido.DadoDeFormularioNaoAlcancado";
    public const string DadoDeMembroForaDaRepeticao = "DocumentoExigido.DadoDeMembroForaDaRepeticao";

    public const string ExigenciaDeEnvioInexistente = "DocumentoExigido.ExigenciaDeEnvioInexistente";
    public const string ExigenciaDeEnvioPropria = "DocumentoExigido.ExigenciaDeEnvioPropria";
    public const string ExigenciaDeEnvioEmCadeia = "DocumentoExigido.ExigenciaDeEnvioEmCadeia";
    public const string ExigenciaDeEnvioNaoAlcancaOPublico = "DocumentoExigido.ExigenciaDeEnvioNaoAlcancaOPublico";
    public const string ExigenciaDeEnvioDeOutroFormulario = "DocumentoExigido.ExigenciaDeEnvioDeOutroFormulario";
    public const string ExigenciaDeEnvioDeOutroTipo = "DocumentoExigido.ExigenciaDeEnvioDeOutroTipo";
    public const string ApresentacoesIncompativeisComAExigenciaDeEnvio = "DocumentoExigido.ApresentacoesIncompativeisComAExigenciaDeEnvio";
    public const string ExigenciaDeEnvioNaInscricao = "DocumentoExigido.ExigenciaDeEnvioNaInscricao";
}
