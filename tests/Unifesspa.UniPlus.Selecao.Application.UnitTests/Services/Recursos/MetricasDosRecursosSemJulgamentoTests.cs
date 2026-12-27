namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Observability;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

public sealed class MetricasDosRecursosSemJulgamentoTests : IDisposable
{
    private const string Quantidade = "uniplus.selecao.recursos_sem_julgamento";
    private const string IdadeDoMaisAntigo = "uniplus.selecao.recursos_sem_julgamento.idade_mais_antigo";
    private const string IdadeDaProcura = "uniplus.selecao.recursos_sem_julgamento.amostra.idade";

    private readonly FakeTimeProvider _relogio = new(new DateTimeOffset(2027, 2, 1, 12, 0, 0, TimeSpan.Zero));
    private readonly MetricasDosRecursosSemJulgamento _metricas;
    private readonly ColetorDeMedidas _coletor;

    public MetricasDosRecursosSemJulgamentoTests()
    {
        _metricas = new(_relogio);
        _coletor = new(_metricas.Medidor);
    }

    [Fact(DisplayName = "Antes da primeira procura, a quantidade e a idade do mais antigo existem na coleta e valem zero")]
    public void SemProcura_ValemZero()
    {
        _coletor.Coletar(Quantidade).Should().ContainSingle().Which.Valor.Should().Be(0);
        _coletor.Coletar(IdadeDoMaisAntigo).Should().ContainSingle().Which.Valor.Should().Be(0);
    }

    [Fact(DisplayName = "A procura publica a quantidade e há quanto tempo o mais antigo esperava, e zera a idade dela")]
    public void Procura_PublicaQuantidadeEIdade()
    {
        _relogio.Advance(TimeSpan.FromMinutes(3));

        _metricas.AtualizarAmostra([Recurso(TimeSpan.FromSeconds(90)), Recurso(TimeSpan.FromSeconds(30))]);

        _coletor.Ultima(Quantidade).Should().Be(2);
        _coletor.Ultima(IdadeDoMaisAntigo).Should().Be(90);
        _coletor.Ultima(IdadeDaProcura).Should().Be(0);
    }

    [Fact(DisplayName = "A procura que não acha recurso volta a quantidade e a idade a zero")]
    public void ProcuraSemRecurso_VoltaAZero()
    {
        _metricas.AtualizarAmostra([Recurso(TimeSpan.FromHours(1))]);

        _metricas.AtualizarAmostra([]);

        _coletor.Ultima(Quantidade).Should().Be(0);
        _coletor.Ultima(IdadeDoMaisAntigo).Should().Be(0);
    }

    [Fact(DisplayName = "Sem nova procura, a idade dela cresce com o relógio desde a subida")]
    public void SemNovaProcura_AIdadeCresce()
    {
        _relogio.Advance(TimeSpan.FromHours(2));

        _coletor.Ultima(IdadeDaProcura).Should().Be(2 * 60 * 60);
    }

    public void Dispose()
    {
        _coletor.Dispose();
        _metricas.Dispose();
    }

    private RecursoSemJulgamento Recurso(TimeSpan espera) =>
        new(Guid.CreateVersion7(), Guid.CreateVersion7(), _relogio.GetUtcNow() - espera);
}
