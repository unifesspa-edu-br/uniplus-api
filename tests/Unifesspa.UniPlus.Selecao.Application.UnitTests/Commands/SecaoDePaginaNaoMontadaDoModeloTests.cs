namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.CenarioDaAplicacaoDoModeloDeFormulario;

public sealed class SecaoDePaginaNaoMontadaDoModeloTests
{
    [Theory]
    [InlineData("OUTRA", false)]
    [InlineData("pagina ruim", true)]
    public async Task Handle_PaginaNaoMontadaEItemEmOutraSecao_ConfereConformeCodigo(string codigo, bool desconhecido)
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = new();
        DadoColetadoInput item = Item("QUILOMBOLA", 0) with { PaginaCodigo = "DADOS" };
        ModeloFormularioView modelo = Modelo(PapelDoFormularioDeTeste.Habilitacao, [item]);
        PaginaDoFormularioInput pagina = EntradaDaPaginaDoFormularioDeTeste.Secao(codigo, 0).ComTitulo("").Construir();
        modelo = modelo with { Conteudo = modelo.Conteudo with { Paginas = [pagina] } };
        Result<AplicacaoDeModeloDto> resultado = await cenario.AplicarAsync(PapelDoFormularioDeTeste.Habilitacao, modelo);
        (string?, string)[] esperadas = desconhecido
            ? [("modelo.paginas[0].codigo", EstruturaFormularioErrorCodes.PaginaCodigoInvalido), ("modelo.paginas[0].apresentacao.titulo", EstruturaFormularioErrorCodes.PaginaTituloInvalido), ("modelo.paginas", EstruturaFormularioErrorCodes.BlocoExigidoAusente)]
            : [("modelo.paginas[0].apresentacao.titulo", EstruturaFormularioErrorCodes.PaginaTituloInvalido), ("modelo.paginas", EstruturaFormularioErrorCodes.BlocoExigidoAusente), ("modelo.itens[0].paginaCodigo", EstruturaFormularioErrorCodes.ItemForaDeSecao)];
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(esperadas);
    }
}
