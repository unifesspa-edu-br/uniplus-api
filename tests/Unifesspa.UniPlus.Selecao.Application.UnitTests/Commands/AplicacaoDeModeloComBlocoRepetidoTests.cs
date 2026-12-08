namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.CenarioDaAplicacaoDoModeloDeFormulario;

public sealed class AplicacaoDeModeloComBlocoRepetidoTests
{
    [Fact]
    public async Task Handle_SegundaRevisaoComTituloVazio_DevolveAmbas()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = new();
        ModeloFormularioView modelo = Modelo(PapelDoFormularioDeTeste.Habilitacao, []);
        PaginaDoFormularioInput revisao = EntradaDaPaginaDoFormularioDeTeste.BlocoDeSistema("REVISAO", 0, "REVISAO_E_ACEITE").ComTitulo("Revisão").Construir();
        modelo = modelo with { Conteudo = modelo.Conteudo with { Paginas = [revisao, revisao with { Codigo = "OUTRA", Ordem = 1, Apresentacao = new("") }] } };
        Result<AplicacaoDeModeloDto> resultado = await cenario.AplicarAsync(PapelDoFormularioDeTeste.Habilitacao, modelo);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("modelo.paginas[1].apresentacao.titulo", EstruturaFormularioErrorCodes.PaginaTituloInvalido),
            ("modelo.paginas[1].bloco", EstruturaFormularioErrorCodes.BlocoRepetido));
    }
}
