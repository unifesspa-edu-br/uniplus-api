namespace Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;

/// <summary>Regras dos campos textuais dos cadastros de atendimento.</summary>
internal static class CamposDoCadastroDeAtendimento
{
    public static CampoTextual Nome(string nomeDoCampo, int maximo, string erroTamanho) =>
        new(nomeDoCampo, maximo, erroTamanho, erroTamanho, FormaDoTexto.ComoDigitado) { Minimo = 2 };

    public static CampoTextual Descricao(string nomeDoCampo, string erroTamanho) =>
        new(nomeDoCampo, 1000, erroTamanho, erroTamanho, FormaDoTexto.ComoDigitado) { Feminino = true };
}
