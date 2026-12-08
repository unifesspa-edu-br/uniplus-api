namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands.CenarioDoHandlerDoModelo;

public sealed class PosicaoDasPaginasDoModeloTests
{
    [Fact]
    public async Task Criar_PaginaNaoLidaAntesDeTituloVazio_IdentificaAsPosicoes()
    {
        PaginaDoFormularioInput primeira = EntradaDaPaginaDoFormularioDeTeste.Secao("DADOS").ComTitulo("Dados").Construir() with
        { Exibicao = [[new CondicaoPrecondicaoInput("CERTIFICADO", "INVALIDO", JsonSerializer.SerializeToElement(true))]] };
        PaginaDoFormularioInput segunda = EntradaDaPaginaDoFormularioDeTeste.BlocoDeSistema("REVISAO", 1, "REVISAO_E_ACEITE").ComTitulo("").Construir();
        Result<Guid> resultado = await new CenarioDoHandlerDoModelo().CriarAsync(Conteudo() with { Paginas = [primeira, segunda] });
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("conteudo.paginas[0].exibicao[0][0].operador", "CondicaoDnf.OperadorInvalido"),
            ("conteudo.paginas[1].apresentacao.titulo", EstruturaFormularioErrorCodes.PaginaTituloInvalido));
    }
}
