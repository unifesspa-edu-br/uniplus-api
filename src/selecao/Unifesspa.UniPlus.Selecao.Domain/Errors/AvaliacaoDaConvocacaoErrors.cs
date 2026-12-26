namespace Unifesspa.UniPlus.Selecao.Domain.Errors;

using System.Globalization;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>As recusas de quem quer assumir, atribuir ou analisar cadastros da banca, com o texto que a pessoa lê.</summary>
public static class AvaliacaoDaConvocacaoErrors
{
    public static DomainError NaoEncontrada() =>
        new(AvaliacaoDaConvocacaoErrorCodes.NaoEncontrada, "O cadastro informado não foi encontrado nesta banca.");

    public static DomainError BancaNaoPermiteAssumir() =>
        new(BancaErrorCodes.NaoPermiteAssumir, "Nesta banca quem avalia não escolhe os cadastros. Peça a atribuição à presidência.");

    public static DomainError JaAtribuida() =>
        new(AvaliacaoDaConvocacaoErrorCodes.JaAtribuida, "Este cadastro já está com uma pessoa avaliadora. Atualize a lista.");

    public static DomainError Reservada() => new(AvaliacaoDaConvocacaoErrorCodes.Reservada,
        "Este cadastro está reservado a quem fez a pré-análise. Escolha outro ou peça a atribuição à presidência.");

    public static DomainError LimiteAtingidoAoAssumir(int limite) =>
        new(AvaliacaoDaConvocacaoErrorCodes.LimiteAtingido, $"Nesta banca cada pessoa fica com no máximo {Quantidade(limite)} em análise.");

    public static DomainError NenhumaInformada() =>
        new(AvaliacaoDaConvocacaoErrorCodes.NenhumaInformada, "Informe ao menos um cadastro.");

    public static DomainError QuantidadeAcimaDoLimite(int maximo) =>
        new(AvaliacaoDaConvocacaoErrorCodes.QuantidadeAcimaDoLimite, $"Informe no máximo {Quantidade(maximo)} por vez.");

    public static DomainError Repetida() =>
        new(AvaliacaoDaConvocacaoErrorCodes.Repetida, "Este cadastro aparece mais de uma vez no pedido.");

    public static DomainError JustificativaInvalida() =>
        new(AvaliacaoDaConvocacaoErrorCodes.JustificativaInvalida, $"Informe a justificativa, com no máximo {TextoSensivel.TamanhoMaximoEmCaracteres} caracteres.");

    public static DomainError DestinoIndisponivel() =>
        new(AvaliacaoDaConvocacaoErrorCodes.DestinoIndisponivel, "A pessoa escolhida não está em exercício nesta banca. Escolha outra.");

    public static DomainError AtribuicaoMudou() =>
        new(AvaliacaoDaConvocacaoErrorCodes.AtribuicaoMudou, "A atribuição deste cadastro mudou durante a operação. Atualize a lista e repita.");

    public static DomainError JaComAPessoaEscolhida() =>
        new(AvaliacaoDaConvocacaoErrorCodes.JaAtribuida, "Este cadastro já está com a pessoa escolhida.");

    public static DomainError LimiteAtingidoAoAtribuir(int limite) =>
        new(AvaliacaoDaConvocacaoErrorCodes.LimiteAtingido, $"Esta atribuição passa do limite de {Quantidade(limite)} em análise por pessoa nesta banca.");

    public static DomainError SemItemADecidir() =>
        new(AvaliacaoDaConvocacaoErrorCodes.SemItemADecidir, "Nenhum documento deste cadastro cabe a esta banca. Avise a presidência.");

    public static DomainError JaConcluida() =>
        new(AvaliacaoDaConvocacaoErrorCodes.JaConcluida, "Devolva o cadastro para nova análise antes de atribuí-lo.");

    public static DomainError JaConcluidaNaFalta() =>
        new(AvaliacaoDaConvocacaoErrorCodes.JaConcluida,
            "O cadastro desta pessoa já tem parecer, e por isso a falta não pode ser registrada. Antes, devolva o cadastro para nova análise.");

    public static DomainError JaTemVoto() =>
        new(AvaliacaoDaConvocacaoErrorCodes.JaTemVoto, "Já há voto sobre esta pessoa, e por isso a falta não pode ser registrada.");

    public static DomainError FaltaRegistrada() =>
        new(AvaliacaoDaConvocacaoErrorCodes.FaltaRegistrada,
            "A falta desta pessoa está registrada, e por isso não há voto nem parecer sobre o cadastro dela. Se o registro estiver errado, corrija-o antes.");

    public static DomainError NaoConcluida() =>
        new(AvaliacaoDaConvocacaoErrorCodes.NaoConcluida, "Só é possível devolver um cadastro com parecer registrado ou, na banca que decide por votação, com a votação encerrada.");

    public static DomainError NaoAtribuidaAVoce() =>
        new(AvaliacaoDaConvocacaoErrorCodes.NaoAtribuidaAVoce, "O cadastro está com outra pessoa ou na lista da banca.");

    public static DomainError SemEnvio() =>
        new(AvaliacaoDaConvocacaoErrorCodes.SemEnvio, "Não há documentos enviados neste cadastro.");

    public static DomainError ResultadoPublicado() =>
        new(AvaliacaoDaConvocacaoErrorCodes.ResultadoPublicado, "Depois da publicação, não é possível votar, contar os votos, registrar ou alterar o parecer, nem devolver o cadastro.");

    public static DomainError EnvioEmAndamento(DateOnly primeiroDiaDaAnalise) => new(AvaliacaoDaConvocacaoErrorCodes.EnvioEmAndamento,
        $"A análise deste cadastro pode começar em {primeiroDiaDaAnalise.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)}, "
        + "depois do fim do período de envio dos documentos e formulários.");

    public static DomainError PrecondicaoRequerida() =>
        new(AvaliacaoDaConvocacaoErrorCodes.PrecondicaoRequerida, "Abra o cadastro de novo e repita a operação.");

    public static DomainError PrecondicaoFalhou() =>
        new(AvaliacaoDaConvocacaoErrorCodes.PrecondicaoFalhou, "Abra o cadastro de novo, confira os documentos e a situação dele e repita a operação.");

    private static string Quantidade(int cadastros) => cadastros == 1 ? "1 cadastro" : $"{cadastros} cadastros";
}
