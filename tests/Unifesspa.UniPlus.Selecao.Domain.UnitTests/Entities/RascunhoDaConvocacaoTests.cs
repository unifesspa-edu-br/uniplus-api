namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class RascunhoDaConvocacaoTests
{
    private static readonly DateTimeOffset Inicio = new(2026, 2, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly JanelaDeTempo Prazo = new(Inicio, Inicio.AddDays(5));

    [Theory(DisplayName = "O rascunho é aceito dentro do prazo, antes do primeiro envio")]
    [InlineData(-1, false, false)]
    [InlineData(0, false, true)]
    [InlineData(5 * 24 * 60, false, true)]
    [InlineData(5 * 24 * 60 + 1, false, false)]
    [InlineData(60, true, false)]
    public void Aceito_PrazoEEnvio_DecidemORascunho(int minutosDepoisDoInicio, bool jaEnviado, bool aceito) =>
        RascunhoDaConvocacao.Aceito(Prazo, jaEnviado, Inicio.AddMinutes(minutosDepoisDoInicio)).Should().Be(aceito);

    [Fact(DisplayName = "Sem o prazo definido, o rascunho não é aceito")]
    public void Aceito_PrazoIncompleto_Recusa() =>
        RascunhoDaConvocacao.Aceito(new JanelaDeTempo(Inicio, null), jaEnviado: false, Inicio).Should().BeFalse();

    [Fact(DisplayName = "Fora do prazo e com o formulário já enviado, as duas recusas saem juntas")]
    public void Recusas_ForaDoPrazoEEnviado_SaemJuntas() =>
        Recusas(Prazo, jaEnviado: true, Inicio.AddDays(6)).Should()
            .Equal(FormularioProcessoErrorCodes.EnvioForaDoPrazo, PreenchimentoDaConvocacaoErrorCodes.RascunhoSoAntesDoEnvio);

    [Fact(DisplayName = "Não há recusa exatamente quando o rascunho é aceito")]
    public void Recusas_CoincidemComOAceite()
    {
        DateTimeOffset[] instantes = [Inicio.AddTicks(-1), Inicio, Inicio.AddDays(5), Inicio.AddDays(5).AddTicks(1)];

        foreach ((DateTimeOffset agora, bool jaEnviado) in instantes.SelectMany(static i => new[] { (i, false), (i, true) }))
        {
            (Recusas(Prazo, jaEnviado, agora).Count == 0).Should().Be(RascunhoDaConvocacao.Aceito(Prazo, jaEnviado, agora));
        }

        Recusas(new JanelaDeTempo(Inicio, null), jaEnviado: false, Inicio).Should().NotBeEmpty();
    }

    private static List<string> Recusas(JanelaDeTempo prazo, bool jaEnviado, DateTimeOffset agora) =>
        [.. RascunhoDaConvocacao.Recusas(prazo, jaEnviado, agora, TimeZoneInfo.Utc).Select(static r => r.Error.Code)];
}
