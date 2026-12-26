namespace Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>Códigos de erro da avaliação que a banca faz de uma convocação.</summary>
public static class AvaliacaoDaConvocacaoErrorCodes
{
    /// <summary>O cadastro já está com uma pessoa avaliadora.</summary>
    public const string JaAtribuida = "AvaliacaoDaConvocacao.JaAtribuida";

    /// <summary>O cadastro está reservado a quem concluiu a pré-análise dele.</summary>
    public const string Reservada = "AvaliacaoDaConvocacao.Reservada";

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

    /// <summary>O cadastro já tem parecer: só depois de devolvido pode ser atribuído, ou a pessoa receber falta.</summary>
    public const string JaConcluida = "AvaliacaoDaConvocacao.JaConcluida";

    /// <summary>Há voto que vale sobre o cadastro, e a pessoa não pode receber falta.</summary>
    public const string JaTemVoto = "AvaliacaoDaConvocacao.JaTemVoto";

    /// <summary>A pessoa tem falta registrada, e não se vota nem se registra parecer sobre o cadastro dela.</summary>
    public const string FaltaRegistrada = "AvaliacaoDaConvocacao.FaltaRegistrada";

    /// <summary>O cadastro não tem parecer vigente, e por isso não há o que devolver.</summary>
    public const string NaoConcluida = "AvaliacaoDaConvocacao.NaoConcluida";

    /// <summary>Quem quer registrar o parecer não tem o cadastro.</summary>
    public const string NaoAtribuidaAVoce = "AvaliacaoDaConvocacao.NaoAtribuidaAVoce";

    /// <summary>A pessoa convocada não enviou os documentos, e não há o que analisar.</summary>
    public const string SemEnvio = "AvaliacaoDaConvocacao.SemEnvio";

    /// <summary>Já saiu o resultado da etapa ou da fase da banca, e o parecer não muda mais.</summary>
    public const string ResultadoPublicado = "AvaliacaoDaConvocacao.ResultadoPublicado";

    /// <summary>A pessoa convocada ainda pode enviar ou mudar os documentos e os formulários da convocação.</summary>
    public const string EnvioEmAndamento = "AvaliacaoDaConvocacao.EnvioEmAndamento";

    /// <summary>A operação sobre o cadastro não informou a versão que foi lida.</summary>
    public const string PrecondicaoRequerida = "AvaliacaoDaConvocacao.PrecondicaoRequerida";

    /// <summary>O cadastro mudou depois da leitura que a operação informa.</summary>
    public const string PrecondicaoFalhou = "AvaliacaoDaConvocacao.PrecondicaoFalhou";

    /// <summary>O texto procurado na lista da banca falta ou tem tamanho fora do aceito.</summary>
    public const string TermoDaBuscaInvalido = "AvaliacaoDaConvocacao.TermoDaBuscaInvalido";
}
