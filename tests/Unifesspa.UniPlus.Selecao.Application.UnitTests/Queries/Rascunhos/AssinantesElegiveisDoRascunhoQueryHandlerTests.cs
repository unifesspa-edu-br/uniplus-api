namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.Rascunhos;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Queries.Rascunhos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

public sealed class AssinantesElegiveisDoRascunhoQueryHandlerTests
{
    private readonly CenarioDoRascunho _cenario = new();

    [Fact]
    public void ToString_AssinanteElegivel_NaoExibeCodigoNemNome()
    {
        AssinanteElegivelDto pessoa = new("conta-ficticia-a", "Pessoa fictícia", new("Unidade fictícia", "UF"));
        pessoa.ToString().Should().NotContain(pessoa.Codigo).And.NotContain(pessoa.Nome);
    }

    [Theory]
    [InlineData("{\"chave\":\"fase\"}", "ProcessoSeletivo.FaseSemUnidadeResponsavel")]
    [InlineData("{\"chave\":\"fase\",\"unidadeResponsavelCodigo\":\"DESCONHECIDA\"}", "FaseCronograma.UnidadeResponsavelNaoEncontrada")]
    public async Task Handle_UnidadeAusenteOuDesconhecida_DevolveErroCorrespondente(string fase, string codigoEsperado)
    {
        RascunhoDeProcessoSeletivo rascunho = CriarRascunho(fase);
        Result<IReadOnlyList<AssinanteElegivelDto>> resultado = await Consultar(rascunho.Id);
        resultado.Error!.Code.Should().Be(codigoEsperado);
        await _cenario.Assinantes.DidNotReceiveWithAnyArgs().ListarAptosDasUnidadesAsync(default!, default);
    }

    [Fact]
    public async Task Handle_FaseInexistente_DevolveNaoEncontrada()
    {
        RascunhoDeProcessoSeletivo rascunho = CriarRascunho("{\"chave\":\"outra\"}");
        (await Consultar(rascunho.Id)).Error!.Code.Should().Be("MotivoDeDecisao.FaseOuEtapaNaoEncontrada");
    }

    [Fact]
    public async Task Handle_PessoaNaUnidadeDaFase_DevolveDadosDaOferta()
    {
        RascunhoDeProcessoSeletivo rascunho = CriarRascunho("{\"chave\":\"fase\",\"unidadeResponsavelCodigo\":\"CEPS\"}");
        _cenario.Unidades.ObterPorIdSemCacheAsync(CenarioDoRascunho.Ceps.Id, Arg.Any<CancellationToken>()).Returns(CenarioDoRascunho.Ceps);
        _cenario.Assinantes.ListarAptosDasUnidadesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([new AssinanteView("conta-ficticia-a", "Pessoa fictícia", CenarioDoRascunho.Ceps.Id, true, true)]);
        Result<IReadOnlyList<AssinanteElegivelDto>> resultado = await Consultar(rascunho.Id);
        resultado.Value.Should().ContainSingle().Which.Unidade.Sigla.Should().Be(CenarioDoRascunho.Ceps.Sigla);
    }

    private RascunhoDeProcessoSeletivo CriarRascunho(string fase) =>
        _cenario.ExisteUmRascunhoNaRevisao1(CenarioDoRascunho.Ceps, "{\"cronograma\":{\"fases\":[" + fase + "]}}");

    private Task<Result<IReadOnlyList<AssinanteElegivelDto>>> Consultar(Guid id) =>
        AssinantesElegiveisDoRascunhoQueryHandler.Handle(new(id, "fase"), _cenario.Rascunhos, _cenario.Verificador,
            _cenario.Unidades, _cenario.Assinantes, new LeituraDosAssinantesDaConfiguracao(_cenario.Assinantes, _cenario.Unidades), CancellationToken.None);
}
