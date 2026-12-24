namespace Unifesspa.UniPlus.Selecao.Domain.Errors;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// As recusas da indicação da banca, com o texto que a pessoa lê. Nenhuma cita pessoa, número de inscrição, modalidade, análise ou
/// banca: quem pede sabe de quem se trata pelo campo da recusa.
/// </summary>
public static class IndicacaoDaBancaErrors
{
    public static DomainError NenhumaInformada() =>
        new(IndicacaoDaBancaErrorCodes.NenhumaInformada, "Informe ao menos uma pessoa.");

    public static DomainError QuantidadeAcimaDoLimite(int maximo) => new(IndicacaoDaBancaErrorCodes.QuantidadeAcimaDoLimite,
        string.Create(System.Globalization.CultureInfo.InvariantCulture, $"Informe no máximo {maximo} pessoas por vez."));

    public static DomainError Repetida() =>
        new(IndicacaoDaBancaErrorCodes.Repetida, "Esta pessoa aparece mais de uma vez no pedido.");

    public static DomainError AnaliseInexistente() =>
        new(IndicacaoDaBancaErrorCodes.AnaliseInexistente, "A análise informada não existe na versão do edital que a chamada segue.");

    public static DomainError AnaliseAutomatica() => new(IndicacaoDaBancaErrorCodes.AnaliseAutomatica,
        "O sistema distribui as pessoas desta análise. Para indicar a banca, mude o modo de distribuição para manual.");

    public static DomainError FiltroDeSituacaoInvalido() =>
        new(IndicacaoDaBancaErrorCodes.FiltroDeSituacaoInvalido, "A situação informada no filtro não existe.");

    public static DomainError FiltroDeDeficienciaNaoSeAplica() => new(IndicacaoDaBancaErrorCodes.FiltroDeDeficienciaNaoSeAplica,
        "O filtro de tipo de deficiência só vale na avaliação biopsicossocial.");

    public static DomainError BancaDeOutraAnalise() =>
        new(IndicacaoDaBancaErrorCodes.BancaDeOutraAnalise, "A banca informada não é desta análise.");

    public static DomainError BancaEncerrada() =>
        new(IndicacaoDaBancaErrorCodes.BancaEncerrada, "A banca informada foi encerrada e não recebe mais pessoas. Escolha outra.");

    public static DomainError BancaNaoPronta() => new(IndicacaoDaBancaErrorCodes.BancaNaoPronta,
        "A banca informada não está confirmada ou não está completa neste momento. Confira a composição ou escolha outra.");

    public static DomainError ConvocacaoDeOutraChamada() =>
        new(IndicacaoDaBancaErrorCodes.ConvocacaoDeOutraChamada, "Esta pessoa não foi convocada nesta chamada.");

    public static DomainError JaTemBanca() =>
        new(IndicacaoDaBancaErrorCodes.JaTemBanca, "Esta pessoa já tem banca nesta análise.");

    public static DomainError EnvioNaoConcluido() =>
        new(IndicacaoDaBancaErrorCodes.EnvioNaoConcluido, "Esta pessoa ainda não concluiu o envio.");

    public static DomainError NaoPassaPelaAnalise() =>
        new(IndicacaoDaBancaErrorCodes.NaoPassaPelaAnalise, "A análise não se aplica a esta pessoa.");

    /// <summary>Não diz qual dado falta.</summary>
    public static DomainError DadoAusenteNaInscricao() => new(IndicacaoDaBancaErrorCodes.DadoAusenteNaInscricao,
        "Falta na inscrição desta pessoa um dado necessário para saber se a análise se aplica a ela.");
}
