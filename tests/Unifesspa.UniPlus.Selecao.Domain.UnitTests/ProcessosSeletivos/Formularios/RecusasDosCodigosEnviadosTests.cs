namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Formularios;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class RecusasDosCodigosEnviadosTests
{
    [Theory]
    [InlineData("texto livre")]
    [InlineData("codigo")]
    [InlineData("_CODIGO")]
    public void RecusasDosCodigosEnviados_ItemOuCampoComTextoInvalido_NaoEcoaCodigo(string codigo)
    {
        Conferir([Item(codigo, 0), Item(codigo, 1)], []).Should().BeEmpty();
        Conferir([], [Grupo("GRUPO", 0, [Item(codigo, 0), Item(codigo, 1)])]).Should().BeEmpty();
    }

    [Fact]
    public void RecusasDosCodigosEnviados_ItemOuCampoComCodigoValido_ApontaCodigo()
    {
        string codigo = new('A', 50);
        Conferir([Item(codigo, 0), Item(codigo, 1)], [])
            .Select(static erro => (erro.Error.Code, erro.Field, erro.Origem))
            .Should().Equal((GrafoFormularioErrorCodes.DadoDuplicado, null, codigo));
        Conferir([], [Grupo("GRUPO", 0, [Item(codigo, 0), Item(codigo, 1)])])
            .Select(static erro => (erro.Error.Code, erro.Field, erro.Origem))
            .Should().Equal((GrafoFormularioErrorCodes.DadoDuplicado, null, codigo));
    }

    [Fact]
    public void RecusasDosCodigosEnviados_ItemComCodigoLongoRepetido_NaoEcoaCodigo()
    {
        string codigo = new('A', 51);
        Conferir([Item(codigo, 0), Item(codigo, 1)], []).Should().BeEmpty();
    }

    [Fact]
    public void RecusasDosCodigosEnviados_GrupoComCodigoValidoRepetido_ApontaCodigo()
    {
        string codigo = new('A', 55);
        Conferir([], [Grupo(codigo, 0, []), Grupo(codigo, 1, [])])
            .Select(static erro => (erro.Error.Code, erro.Field, erro.Origem))
            .Should().Equal((GrafoFormularioErrorCodes.DadoDuplicado, null, codigo));
    }

    [Fact]
    public void RecusasDosCodigosEnviados_CampoComCodigoLongoRepetido_NaoEcoaCodigo()
    {
        string codigo = new('A', 51);
        Conferir([], [Grupo("GRUPO", 0, [Item(codigo, 0), Item(codigo, 1)])]).Should().BeEmpty();
    }

    private static IReadOnlyList<FieldError> Conferir(IReadOnlyList<ItemDoGrafo> itens, IReadOnlyList<GrupoDoGrafo> grupos)
    {
        FormularioProcesso formulario = LigacaoAoFormulario.FormularioNoPapel(PapelDoFormularioDeTeste.Inscricao);
        ConfiguracaoDeclarada configuracao = ApoioDaConferenciaDosFormularios.Configuracao([formulario], [], []);
        return ConferenciaDaGravacaoComPartesRecusadas.RecusasDosCodigosEnviados(configuracao, formulario.Codigo, itens, grupos, CatalogoDosDadosCitados.Vazio);
    }

    private static ItemDoGrafo Item(string codigo, int ordem) => new(codigo, ordem, null, []);

    private static GrupoDoGrafo Grupo(string codigo, int ordem, IReadOnlyList<ItemDoGrafo> campos) => new(codigo, ordem, null, [], campos);
}
