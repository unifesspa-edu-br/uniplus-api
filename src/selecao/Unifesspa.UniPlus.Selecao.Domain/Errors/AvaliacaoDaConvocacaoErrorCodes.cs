namespace Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>Códigos de erro da avaliação que a banca faz de uma convocação.</summary>
public static class AvaliacaoDaConvocacaoErrorCodes
{
    /// <summary>O cadastro já está com uma pessoa avaliadora.</summary>
    public const string JaAtribuida = "AvaliacaoDaConvocacao.JaAtribuida";

    /// <summary>O cadastro não existe ou não é da banca informada.</summary>
    public const string NaoEncontrada = "AvaliacaoDaConvocacao.NaoEncontrada";

    /// <summary>A pessoa já tem a quantidade de cadastros que a banca permite.</summary>
    public const string LimiteAtingido = "AvaliacaoDaConvocacao.LimiteAtingido";

    /// <summary>O pedido não traz nenhum cadastro.</summary>
    public const string NenhumaInformada = "AvaliacaoDaConvocacao.NenhumaInformada";

    /// <summary>O pedido traz mais cadastros do que aceita por vez.</summary>
    public const string QuantidadeAcimaDoLimite = "AvaliacaoDaConvocacao.QuantidadeAcimaDoLimite";

    /// <summary>O mesmo cadastro aparece mais de uma vez no pedido.</summary>
    public const string Repetida = "AvaliacaoDaConvocacao.Repetida";

    /// <summary>A justificativa de quem atribui falta ou passa do tamanho.</summary>
    public const string JustificativaInvalida = "AvaliacaoDaConvocacao.JustificativaInvalida";

    /// <summary>A pessoa escolhida para receber os cadastros não está em exercício na banca.</summary>
    public const string DestinoIndisponivel = "AvaliacaoDaConvocacao.DestinoIndisponivel";

    /// <summary>O cadastro passou a outra pessoa enquanto o pedido esperava.</summary>
    public const string AtribuicaoMudou = "AvaliacaoDaConvocacao.AtribuicaoMudou";

    /// <summary>Nenhum documento do cadastro cabe à banca, e por isso não há parecer a registrar.</summary>
    public const string SemItemADecidir = "AvaliacaoDaConvocacao.SemItemADecidir";

    /// <summary>O cadastro já tem parecer e só pode ser atribuído depois de devolvido.</summary>
    public const string JaConcluida = "AvaliacaoDaConvocacao.JaConcluida";

    /// <summary>O cadastro não tem parecer vigente, e por isso não há o que devolver.</summary>
    public const string NaoConcluida = "AvaliacaoDaConvocacao.NaoConcluida";

    /// <summary>Quem quer registrar o parecer não tem o cadastro.</summary>
    public const string NaoAtribuidaAVoce = "AvaliacaoDaConvocacao.NaoAtribuidaAVoce";
}
