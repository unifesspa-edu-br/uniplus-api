namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Conferencias;

using System.Globalization;
using System.IO;
using System.Text.Json;

using AwesomeAssertions;


/// <summary>
/// Guarda o arquivo de seed do calendário de dias úteis
/// (<c>seeds/seed-calendario-dias-uteis.json</c>) contra edições que passariam
/// despercebidas: uma abrangência fora do vocabulário fechado, uma referência
/// territorial incoerente, ou uma data duplicada.
/// </summary>
/// <remarks>
/// Mesmo espírito de <see cref="SeedTiposAtoTests"/>: lê o arquivo real, não uma
/// cópia em memória — trocar um valor no JSON precisa quebrar algum destes testes.
/// </remarks>
public sealed class SeedCalendarioDiasUteisTests
{
    private const string CaminhoRelativo = "seeds/seed-calendario-dias-uteis.json";
    private const string IbgeDeMaraba = "1504208";
    private const int DescricaoMaxLength = 200;

    private static readonly string[] AbrangenciasValidas = ["NACIONAL", "ESTADUAL", "MUNICIPAL", "INSTITUCIONAL"];
    private static readonly JsonSerializerOptions Opcoes = new(JsonSerializerDefaults.Web);

    [Fact(DisplayName = "O arquivo de seed existe e traz os 31 dias não úteis do calendário de referência de 2026 e 2027")]
    public void Seed_TrazOsTrintaEUmDiasDe2026E2027()
    {
        Carregar().DiasNaoUteis.Should().HaveCount(31);
    }

    [Fact(DisplayName = "Toda abrangência do seed está no vocabulário fechado, em UPPER_SNAKE")]
    public void Seed_AbrangenciaNoVocabularioFechado()
    {
        foreach (DiaSeed dia in Carregar().DiasNaoUteis)
        {
            AbrangenciasValidas.Should().Contain(
                dia.Abrangencia, $"{dia.Data}: '{dia.Abrangencia}' não é abrangência que o agregado aceita");
        }
    }

    [Fact(DisplayName = "UF só aparece em dia de abrangência estadual, e sempre presente nela")]
    public void Seed_UfSoParaEstadual()
    {
        foreach (DiaSeed dia in Carregar().DiasNaoUteis)
        {
            if (dia.Abrangencia == "ESTADUAL")
            {
                dia.Uf.Should().NotBeNullOrWhiteSpace($"{dia.Data} é estadual e precisa declarar a UF");
            }
            else
            {
                dia.Uf.Should().BeNull($"{dia.Data} não é estadual — UF só se aplica a essa abrangência");
            }
        }
    }

    [Fact(DisplayName = "A referência de município só aparece em dia municipal, e sempre completa")]
    public void Seed_ReferenciaMunicipalSoParaMunicipal()
    {
        foreach (DiaSeed dia in Carregar().DiasNaoUteis)
            ConferirReferenciaMunicipal(dia);
    }

    private static void ConferirReferenciaMunicipal(DiaSeed dia)
    {
        if (dia.Abrangencia == "MUNICIPAL")
        {
            dia.MunicipioIbge.Should().Be(IbgeDeMaraba);
            dia.MunicipioNome.Should().NotBeNullOrWhiteSpace();
            dia.MunicipioUf.Should().Be("PA");
            return;
        }

        dia.MunicipioIbge.Should().BeNull();
        dia.MunicipioNome.Should().BeNull();
        dia.MunicipioUf.Should().BeNull();
    }

    [Fact(DisplayName = "Só o aniversário de Marabá e o padroeiro São Félix de Valois são feriado municipal")]
    public void Seed_ApenasAsDatasDecididasSaoMunicipais()
    {
        CalendarioSeed calendario = Carregar();

        IReadOnlyList<string> municipais =
            [.. calendario.DiasNaoUteis.Where(d => d.Abrangencia == "MUNICIPAL").Select(d => d.Data).Order(StringComparer.Ordinal)];
        municipais.Should().BeEquivalentTo(["2026-04-05", "2026-11-20", "2027-11-20"]);

        IReadOnlyList<string> estaduais =
            [.. calendario.DiasNaoUteis.Where(d => d.Abrangencia == "ESTADUAL").Select(d => d.Data).Order(StringComparer.Ordinal)];
        estaduais.Should().BeEquivalentTo(["2026-08-15", "2027-08-15"]);
    }

    [Fact(DisplayName = "Nenhum dia não útil está duplicado")]
    public void Seed_SemDataDuplicada()
    {
        (string Data, string Abrangencia, string? MunicipioIbge, string? Uf)[] chaves =
            [.. Carregar().DiasNaoUteis.Select(d => (d.Data, d.Abrangencia, d.MunicipioIbge, d.Uf))];

        chaves.Should().OnlyHaveUniqueItems();
    }

    [Fact(DisplayName = "Toda descrição do seed é não vazia e respeita o limite do agregado")]
    public void Seed_DescricaoDentroDoLimite()
    {
        foreach (DiaSeed dia in Carregar().DiasNaoUteis)
        {
            dia.Descricao.Should().NotBeNullOrWhiteSpace();
            dia.Descricao.Length.Should().BeLessThanOrEqualTo(
                DescricaoMaxLength, $"{dia.Data}: descrição maior que o agregado aceita");
        }
    }

    [Fact(DisplayName = "Toda data do calendário pertence aos anos de referência 2026 ou 2027")]
    public void Seed_TodaDataEm2026Ou2027()
    {
        foreach (DiaSeed dia in Carregar().DiasNaoUteis)
        {
            DateOnly.Parse(dia.Data, CultureInfo.InvariantCulture).Year.Should().BeOneOf(
                [2026, 2027], $"{dia.Data} deveria pertencer ao calendário de referência 2026 ou 2027");
        }
    }

    private static CalendarioSeed Carregar()
    {
        string caminho = Path.Join(AppContext.BaseDirectory, CaminhoRelativo);

        File.Exists(caminho).Should().BeTrue($"o seed do calendário de dias úteis precisa existir em {CaminhoRelativo}");

        CalendarioSeed[]? calendarios = JsonSerializer.Deserialize<CalendarioSeed[]>(File.ReadAllText(caminho), Opcoes);

        calendarios.Should().NotBeNull();
        calendarios!.Should().ContainSingle("o arquivo semeia um único calendário de referência");
        return calendarios[0];
    }

    public sealed record CalendarioSeed(string VersaoDoCalendario, DiaSeed[] DiasNaoUteis);

    public sealed record DiaSeed(
        string Abrangencia,
        string? MunicipioIbge,
        string? MunicipioNome,
        string? MunicipioUf,
        string? Uf,
        string Data,
        string Descricao);
}
