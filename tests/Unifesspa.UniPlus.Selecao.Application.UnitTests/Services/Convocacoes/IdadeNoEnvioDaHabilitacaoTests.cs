namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Convocacoes;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

public sealed class IdadeNoEnvioDaHabilitacaoTests
{
    private static readonly TimeZoneInfo Belem = TimeZoneInfo.FindSystemTimeZoneById("America/Belem");
    private static readonly DateTimeOffset Instante = new(2027, 1, 29, 15, 0, 0, TimeSpan.Zero);

    [Theory(DisplayName = "A idade muda no dia do aniversário, contado no fuso institucional")]
    [InlineData("2009-01-30", "2027-01-29T15:00:00Z", 17)]
    [InlineData("2009-01-29", "2027-01-29T15:00:00Z", 18)]
    [InlineData("1981-01-30", "2027-01-29T15:00:00Z", 45)]
    [InlineData("1981-01-29", "2027-01-29T15:00:00Z", 46)]
    [InlineData("1967-01-30", "2027-01-29T15:00:00Z", 59)]
    [InlineData("1967-01-29", "2027-01-29T15:00:00Z", 60)]
    [InlineData("2009-01-30", "2027-01-30T02:59:59Z", 17)]
    [InlineData("2009-01-30", "2027-01-30T03:00:00Z", 18)]
    [InlineData("2008-02-29", "2026-02-27T15:00:00Z", 17)]
    [InlineData("2008-02-29", "2026-02-28T15:00:00Z", 18)]
    public void Calcular_AnosCompletosNoDia(string nascimento, string instante, int anos)
    {
        DadoResolvido idade = Calcular(nascimento, DateTimeOffset.Parse(instante, System.Globalization.CultureInfo.InvariantCulture));

        (idade.Estado, idade.Valor!.Value.GetInt32()).Should().Be((EstadoDado.Resolvido, anos));
    }

    [Fact(DisplayName = "Sem envio, sem data de nascimento ou com data inválida, a idade fica indeterminada")]
    public void Calcular_SemOQueApurar_Indeterminado()
    {
        DadoResolvido[] idades =
        [
            IdadeNoEnvioDaHabilitacao.Calcular(Nascimento("2009-01-29"), noDiaDe: null),
            IdadeNoEnvioDaHabilitacao.Calcular(new Dictionary<string, JsonElement>(), new EnvioDasRespostas(Instante, Belem)),
            Calcular("29/01/2009", Instante),
        ];

        idades.Should().OnlyContain(static idade => idade.Estado == EstadoDado.Indeterminado);
    }

    [Fact(DisplayName = "Vale o menor instante entre os obrigatórios: o facultativo, como o do recurso, e o rascunho não contam")]
    public void PrimeiroEnvio_MenorDosObrigatorios()
    {
        HashSet<string> obrigatorios = new(["HABILITACAO", "RENDA", "SAUDE"], StringComparer.Ordinal);
        (string, DateTimeOffset?)[] enviados = [("RECURSO", Instante), ("HABILITACAO", Instante.AddDays(3)), ("RENDA", Instante.AddDays(1)), ("SAUDE", null)];

        IdadeNoEnvioDaHabilitacao.PrimeiroEnvio(obrigatorios, enviados).Should().Be(Instante.AddDays(1));
        IdadeNoEnvioDaHabilitacao.PrimeiroEnvio(obrigatorios, [enviados[0], enviados[3]]).Should().BeNull();
        IdadeNoEnvioDaHabilitacao.PrimeiroEnvio(obrigatorios, []).Should().BeNull();
    }

    private static DadoResolvido Calcular(string nascimento, DateTimeOffset instante) =>
        IdadeNoEnvioDaHabilitacao.Calcular(Nascimento(nascimento), new EnvioDasRespostas(instante, Belem));

    private static Dictionary<string, JsonElement> Nascimento(string valor) =>
        new(StringComparer.Ordinal) { ["DATA_NASCIMENTO"] = JsonSerializer.SerializeToElement(valor) };
}
