namespace Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>Recusas da indicação da banca pela unidade.</summary>
public static class IndicacaoDaBancaErrorCodes
{
    public const string NenhumaInformada = "IndicacaoDaBanca.NenhumaInformada";
    public const string QuantidadeAcimaDoLimite = "IndicacaoDaBanca.QuantidadeAcimaDoLimite";
    public const string Repetida = "IndicacaoDaBanca.Repetida";
    public const string AnaliseInexistente = "IndicacaoDaBanca.AnaliseInexistente";
    public const string AnaliseAutomatica = "IndicacaoDaBanca.AnaliseAutomatica";
    public const string BancaDeOutraAnalise = "IndicacaoDaBanca.BancaDeOutraAnalise";
    public const string BancaEncerrada = "IndicacaoDaBanca.BancaEncerrada";
    public const string BancaNaoPronta = "IndicacaoDaBanca.BancaNaoPronta";
    public const string ConvocacaoDeOutraChamada = "IndicacaoDaBanca.ConvocacaoDeOutraChamada";
    public const string JaTemBanca = "IndicacaoDaBanca.JaTemBanca";
    public const string EnvioNaoConcluido = "IndicacaoDaBanca.EnvioNaoConcluido";
    public const string NaoPassaPelaAnalise = "IndicacaoDaBanca.NaoPassaPelaAnalise";
    public const string DadoAusenteNaInscricao = "IndicacaoDaBanca.DadoAusenteNaInscricao";
    public const string FiltroDeSituacaoInvalido = "IndicacaoDaBanca.FiltroDeSituacaoInvalido";
    public const string FiltroDeDeficienciaNaoSeAplica = "IndicacaoDaBanca.FiltroDeDeficienciaNaoSeAplica";
}
