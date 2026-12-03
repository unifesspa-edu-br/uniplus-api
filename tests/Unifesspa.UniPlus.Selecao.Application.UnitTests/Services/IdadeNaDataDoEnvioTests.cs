namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class IdadeNaDataDoEnvioTests
{
    [Theory]
    [InlineData(1966, 6, 15, 2026, 6, 14, 59)]
    [InlineData(1966, 6, 15, 2026, 6, 15, 60)]
    [InlineData(1966, 6, 15, 2026, 6, 16, 60)]
    [InlineData(2000, 2, 29, 2025, 2, 27, 24)]
    [InlineData(2000, 2, 29, 2025, 2, 28, 25)]
    [InlineData(2000, 2, 29, 2024, 2, 29, 24)]
    public void IdadeEmAnos_EmTornoDoAniversario_ContaAnosCompletos(int ano, int mes, int dia, int anoReferencia, int mesReferencia, int diaReferencia, int esperado)
    {
        DerivadosDoSistemaInscricao.IdadeEmAnos(new DateOnly(ano, mes, dia), new DateOnly(anoReferencia, mesReferencia, diaReferencia))
            .Should().Be(esperado);
    }

    [Theory]
    [InlineData("1966-06-15", "2026-06-14", 59)]
    [InlineData("1966-06-15", "2026-06-15", 60)]
    [InlineData("1966-06-15", "2026-06-16", 60)]
    [InlineData("2000-02-29", "2025-02-27", 24)]
    [InlineData("2000-02-29", "2025-02-28", 25)]
    [InlineData("2000-02-29", "2024-02-29", 24)]
    public async Task Apurar_ComNascimento_CalculaAnosCompletos(string nascimento, string dia, int esperado)
    {
        Dictionary<string, JsonElement> respostas = new Dictionary<string, JsonElement>(StringComparer.Ordinal) { ["DATA_NASCIMENTO"] = JsonSerializer.SerializeToElement(nascimento) };
        IReadOnlyDictionary<string, DadoResolvido> apurados = await DerivadosDoSistemaInscricao.ApurarAsync(respostas, [], Substitute.For<IConferenciaEnderecoGeo>(),
            new HashSet<string>([DerivadosDoSistemaInscricao.IdadeNaDataDoEnvio], StringComparer.Ordinal), DateOnly.Parse(dia, System.Globalization.CultureInfo.InvariantCulture));
        apurados[DerivadosDoSistemaInscricao.IdadeNaDataDoEnvio].Valor!.Value.GetInt32().Should().Be(esperado);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("data inválida")]
    public async Task Apurar_SemNascimentoValido_FicaIndeterminado(string? nascimento)
    {
        Dictionary<string, JsonElement> respostas = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        if (nascimento is not null) respostas["DATA_NASCIMENTO"] = JsonSerializer.SerializeToElement(nascimento);
        IReadOnlyDictionary<string, DadoResolvido> apurados = await DerivadosDoSistemaInscricao.ApurarAsync(respostas, [], Substitute.For<IConferenciaEnderecoGeo>(),
            new HashSet<string>([DerivadosDoSistemaInscricao.IdadeNaDataDoEnvio], StringComparer.Ordinal), new DateOnly(2026, 1, 1));
        apurados[DerivadosDoSistemaInscricao.IdadeNaDataDoEnvio].Estado.Should().Be(EstadoDado.Indeterminado);
    }

    [Fact]
    public void DiaDaIdade_InscricaoEnviadaSemData_NaoUsaDiaDaLeituraOuCorrecao()
    {
        Inscricao inscricao = InscricaoEnviadaSemData();
        DerivadosDoSistemaInscricao.DiaDaIdade(inscricao, new DateOnly(2026, 1, 15)).Should().BeNull();
        DerivadosDoSistemaInscricao.DiaDaIdade(inscricao, new DateOnly(2027, 1, 15)).Should().BeNull();
        inscricao.Formulario.DatasDeReferenciaDosDerivados.Should().BeEmpty();
    }

    private static Inscricao InscricaoEnviadaSemData() => Inscricao.Reidratar(Guid.CreateVersion7(), Guid.CreateVersion7(),
        TitularDaInscricao.Reidratar(PersonasDeTeste.FernandaDrumond, "conta-1", "https://issuer"),
        EstadoDaInscricao.Reidratar(SituacaoInscricao.Enviada, "000123", CancelamentoDaInscricao.Reidratar(null, null, null)),
        FormularioDaInscricao.Reidratar(Guid.CreateVersion7(), PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null),
            new Dictionary<string, JsonElement>(), new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(), []),
            new Dictionary<string, JsonElement>(), new Dictionary<string, DefinicaoDaResposta>(), FormulariosDasRespostas.Vazio),
        1, new DatasDeGravacaoDaInscricao(default, null));

    [Fact]
    public async Task Apurar_SemDiaDoEnvio_FicaIndeterminado()
    {
        Dictionary<string, JsonElement> respostas = new(StringComparer.Ordinal) { ["DATA_NASCIMENTO"] = JsonSerializer.SerializeToElement("1966-01-16") };
        IReadOnlyDictionary<string, DadoResolvido> apurados = await DerivadosDoSistemaInscricao.ApurarAsync(respostas, [], Substitute.For<IConferenciaEnderecoGeo>(),
            new HashSet<string>([DerivadosDoSistemaInscricao.IdadeNaDataDoEnvio], StringComparer.Ordinal), null);
        apurados[DerivadosDoSistemaInscricao.IdadeNaDataDoEnvio].Estado.Should().Be(EstadoDado.Indeterminado);
        DerivadosDoSistemaInscricao.Calcular(respostas, [], new ConferenciaDosEnderecos([], new Dictionary<string, CepResolvido>(), null), null)
            .Valores.Should().NotContainKey(DerivadosDoSistemaInscricao.IdadeNaDataDoEnvio);
    }

    [Theory]
    [InlineData("2027-01-01T02:30:00Z", -3, "1967-01-01", 59)]
    [InlineData("2026-06-14T21:10:00Z", 3, "1966-06-15", 60)]
    public async Task Apurar_InstanteNoFusoDoPeriodo_UsaDiaLocal(string instante, int horas, string nascimento, int esperado)
    {
        FakeTimeProvider relogio = new(DateTimeOffset.Parse(instante, System.Globalization.CultureInfo.InvariantCulture));
        TimeZoneInfo fuso = TimeZoneInfo.CreateCustomTimeZone("periodo", TimeSpan.FromHours(horas), "periodo", "periodo");
        DateOnly dia = new EnvioDasRespostas(relogio.GetUtcNow(), fuso).Dia;
        Dictionary<string, JsonElement> respostas = new Dictionary<string, JsonElement>(StringComparer.Ordinal) { ["DATA_NASCIMENTO"] = JsonSerializer.SerializeToElement(nascimento) };
        IReadOnlyDictionary<string, DadoResolvido> apurados = await DerivadosDoSistemaInscricao.ApurarAsync(respostas, [], Substitute.For<IConferenciaEnderecoGeo>(),
            new HashSet<string>([DerivadosDoSistemaInscricao.IdadeNaDataDoEnvio], StringComparer.Ordinal), dia);
        apurados[DerivadosDoSistemaInscricao.IdadeNaDataDoEnvio].Valor!.Value.GetInt32().Should().Be(esperado);
    }
}
