namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.CadastrosDaBanca;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Queries.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public sealed class FiltroPedidoDeCadastrosTests
{
    [Fact]
    public void Resolver_TodosOsFiltros_LeCadaUm()
    {
        Guid chamada = Guid.CreateVersion7();

        FiltroPedidoDeCadastros.Resolver("EM_ANALISE", "LB_Q", chamada).Value
            .Should().Be(new FiltroDeCadastros(SituacaoDoCadastroNaBanca.EmAnalise, "LB_Q", chamada));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Resolver_SemFiltro_NaoRestringe(string? vazio) =>
        FiltroPedidoDeCadastros.Resolver(vazio, vazio, null).Value.Should().Be(new FiltroDeCadastros(null, null, null));

    [Fact]
    public void Resolver_Concluida_FiltraPelosCadastrosComParecer() =>
        FiltroPedidoDeCadastros.Resolver("CONCLUIDA", null, null).Value!.Situacao.Should().Be(SituacaoDoCadastroNaBanca.Concluida);

    [Theory]
    [InlineData("DEVOLVIDA")]
    [InlineData("EmAnalise")]
    [InlineData("2")]
    public void Resolver_SituacaoDesconhecida_RecusaNoCampo(string situacao)
    {
        Result<FiltroDeCadastros> filtro = FiltroPedidoDeCadastros.Resolver(situacao, null, null);

        filtro.Errors.Should().ContainSingle().Which.Should().BeEquivalentTo(
            new { Field = "situacao", Error = new { Code = FiltroPedidoDeCadastros.SituacaoInvalida } });
    }
}
