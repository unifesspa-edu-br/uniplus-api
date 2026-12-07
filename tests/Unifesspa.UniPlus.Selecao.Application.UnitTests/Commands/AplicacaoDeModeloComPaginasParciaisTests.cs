namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.CenarioDaAplicacaoDoModeloDeFormulario;

public sealed class AplicacaoDeModeloComPaginasParciaisTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task Handle_PaginaRecusada_NaoAcrescentaRecusasFalsas(int indice)
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = new();
        ModeloFormularioView modelo = Modelo(PapelDoFormularioDeTeste.Habilitacao, [Item("QUILOMBOLA", 0)]);
        PaginaDoFormularioInput[] paginas = modelo.Conteudo.Paginas!.ToArray();
        paginas[indice] = paginas[indice] with { Tipo = "invalido" };
        modelo = modelo with { Conteudo = modelo.Conteudo with { Paginas = paginas } };

        Result<AplicacaoDeModeloDto> resultado = await cenario.AplicarAsync(PapelDoFormularioDeTeste.Habilitacao, modelo);

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ($"modelo.paginas[{indice}].tipo", EstruturaFormularioErrorCodes.TipoDePaginaObrigatorio));
    }

    [Fact]
    public async Task Handle_PaginaRecusadaECitacaoIndependente_DevolveAmbas()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = new();
        DadoColetadoInput item = ItemQueCita(Item("CERTIFICADO", 0), "QUILOMBOLA", "IGUAL", true);
        ModeloFormularioView modelo = Modelo(PapelDoFormularioDeTeste.Habilitacao, [item]);
        PaginaDoFormularioInput[] paginas = modelo.Conteudo.Paginas!.ToArray();
        paginas[0] = paginas[0] with { Tipo = "invalido" };
        modelo = modelo with { Conteudo = modelo.Conteudo with { Paginas = paginas } };
        Result<AplicacaoDeModeloDto> resultado = await cenario.AplicarAsync(PapelDoFormularioDeTeste.Habilitacao, modelo);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("modelo.paginas[0].tipo", EstruturaFormularioErrorCodes.TipoDePaginaObrigatorio),
            (null, GrafoFormularioErrorCodes.CitaDadoNaoConhecido));
    }
}
