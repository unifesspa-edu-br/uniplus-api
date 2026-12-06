namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioFormulariosDoProcesso;

public sealed class CitacoesOrfasDoCatalogoTests
{
    private static readonly CatalogoDosDadosCitados Catalogo = new(
        new Dictionary<string, string>(StringComparer.Ordinal), [],
        new Dictionary<string, IReadOnlyCollection<string>>(StringComparer.Ordinal) { ["DERIVADO"] = ["TEM_RENDA"] });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DefinirDadosColetados_DependeDeRespostaDoCatalogo_RecusaSemAlterar(bool substituir)
    {
        ProcessoSeletivo processo = ComCitacao();
        DadoColetado[] novos = substituir ? [Item("COR_RACA", 0)] : [];
        Result resultado = processo.DefinirDadosColetados(FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Inscricao), novos, Catalogo);
        DomainError? erro = resultado.Error;
        Assert.NotNull(erro);
        erro.Code.Should().Be(GrafoFormularioErrorCodes.CitaDadoNaoConhecido);
        processo.Declaracao().Coleta.Itens.Should().Contain(item => item.DadoCodigo == "TEM_RENDA");
    }

    [Fact]
    public void DefinirDadosColetados_MantemRespostaDoCatalogo_Aceita()
    {
        ProcessoSeletivo processo = ComCitacao();
        Result resultado = processo.DefinirDadosColetados(FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Inscricao),
            [Item("TEM_RENDA", 0), Item("COR_RACA", 1)], Catalogo);
        resultado.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void RemoverFormulario_DependeDeRespostaDoCatalogo_RecusaSemAlterar()
    {
        ProcessoSeletivo processo = ComCitacao();
        Result resultado = processo.RemoverFormulario(FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Inscricao), Catalogo);
        DomainError? erro = resultado.Error;
        Assert.NotNull(erro);
        erro.Code.Should().Be(GrafoFormularioErrorCodes.CitaDadoNaoConhecido);
        processo.FormularioDe(PapelDoFormularioDeTeste.Inscricao).Should().NotBeNull();
    }

    private static ProcessoSeletivo ComCitacao()
    {
        ProcessoSeletivo processo = ComHabilitacao();
        processo.DefinirItens([Item("TEM_RENDA", 0)]).IsSuccess.Should().BeTrue();
        processo.DefinirDadosColetados(FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Habilitacao),
            [ItemQueCita("COMPROVANTE_RENDA", 0, "DERIVADO")], Catalogo).IsSuccess.Should().BeTrue();
        return processo;
    }
}
