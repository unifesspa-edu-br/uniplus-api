namespace Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>Recusas do que a pessoa convocada preenche.</summary>
public static class PreenchimentoDaConvocacaoErrorCodes
{
    public const string ConvocacaoNaoEncontrada = "PreenchimentoDaConvocacao.ConvocacaoNaoEncontrada";
    public const string FormularioNaoEncontrado = "PreenchimentoDaConvocacao.FormularioNaoEncontrado";
    public const string RascunhoSoAntesDoEnvio = "PreenchimentoDaConvocacao.RascunhoSoAntesDoEnvio";
    public const string EnviadoEmOutraConvocacao = "PreenchimentoDaConvocacao.EnviadoEmOutraConvocacao";
    public const string ExigenciaSemDecisao = "PreenchimentoDaConvocacao.ExigenciaSemDecisao";
    public const string VinculoNaoVerificado = "PreenchimentoDaConvocacao.VinculoNaoVerificado";
    public const string EmailNaoConfirmado = "PreenchimentoDaConvocacao.EmailNaoConfirmado";
    public const string CadastroEmAnalise = "PreenchimentoDaConvocacao.CadastroEmAnalise";
}
