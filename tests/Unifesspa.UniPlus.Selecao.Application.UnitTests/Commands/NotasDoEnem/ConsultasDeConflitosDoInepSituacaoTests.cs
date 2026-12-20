namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.NotasDoEnem;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.Queries.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public sealed class ConsultasDeConflitosDoInepSituacaoTests
{
    private CenarioDoEnemDeTeste _cenario = new(true, "2025");
    private readonly ILeitorDosConflitosDoRetornoDoInep _leitor = Substitute.For<ILeitorDosConflitosDoRetornoDoInep>();

    [Theory]
    [InlineData(0, true, true)]
    [InlineData(-31, true, false)]
    [InlineData(31, true, false)]
    [InlineData(0, false, false)]
    [InlineData(31, false, false)]
    public async Task Consultar_PeriodoEVigencia_DeterminamSeDecisaoPodeSerRegistrada(int dias, bool vigente, bool editavel)
    {
        ConflitoDoRetornoDoInepDto conflito = await ConsultarAsync(dias, vigente);
        conflito.Situacao.Editavel.Should().Be(editavel);
        conflito.Situacao.Vigente.Should().Be(vigente);
    }

    [Fact]
    public async Task Consultar_PeriodoDaFaseIncompleto_NaoPermiteRegistrarDecisao()
    {
        _cenario = new CenarioDoEnemDeTeste(true, false, "2025");
        ConflitoDoRetornoDoInepDto conflito = await ConsultarAsync(0, true);
        conflito.Situacao.Editavel.Should().BeFalse();
    }

    [Fact]
    public async Task Consultar_Conflito_SerializaSituacaoAgrupada()
    {
        ConflitoDoRetornoDoInepDto conflito = await ConsultarAsync(0, true);
        using JsonDocument documento = JsonDocument.Parse(JsonSerializer.Serialize(conflito, JsonSerializerOptions.Web));
        JsonElement raiz = documento.RootElement;
        JsonElement situacao = raiz.GetProperty("situacao");
        situacao.GetProperty("vigente").GetBoolean().Should().BeTrue();
        situacao.GetProperty("pendente").GetBoolean().Should().Be(conflito.Situacao.Pendente);
        situacao.GetProperty("editavel").GetBoolean().Should().BeTrue();
        raiz.TryGetProperty("vigente", out _).Should().BeFalse();
        raiz.TryGetProperty("pendente", out _).Should().BeFalse();
    }

    private async Task<ConflitoDoRetornoDoInepDto> ConsultarAsync(int dias, bool vigente)
    {
        ConflitoDoRetornoDoInep conflito = new(Guid.NewGuid(), Guid.NewGuid(), new(Guid.NewGuid(), null, Guid.NewGuid(), null, null), vigente, [], [], []);
        _leitor.ListarAsync(default, default, default!, default).ReturnsForAnyArgs(new[] { conflito });
        var contexto = new ContextoDaVersaoFixadaResolver(Substitute.For<IProcessoSeletivoRepository>(), null!);
        var consulta = new ConsultaDosConflitosDoInep(_cenario.Escopos(CenarioDoEnemDeTeste.DepoisDoEncerramento), _leitor,
            Substitute.For<IVerificadorDeAcesso>(), Substitute.For<ILoteDeNotasDoEnemRepository>(), contexto,
            new FakeTimeProvider(CenarioDoEnemDeTeste.DepoisDoEncerramento.AddDays(dias)));
        var query = new ListarConflitosDoRetornoDoInepQuery(_cenario.ProcessoId, _cenario.EtapaDoEnem.Id, "2025", _cenario.VersaoId);
        Result<IReadOnlyList<ConflitoDoRetornoDoInepDto>> resultado = await consulta.ConsultarAsync(query, null, CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue();
        return resultado.Value!.Single();
    }
}
