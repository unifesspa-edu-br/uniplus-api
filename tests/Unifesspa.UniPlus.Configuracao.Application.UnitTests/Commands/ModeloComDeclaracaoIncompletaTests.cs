namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Application.Commands.ModelosFormulario;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands.CenarioDoHandlerDoModelo;

public sealed class ModeloComDeclaracaoIncompletaTests
{
    [Fact]
    public async Task Criar_DeclaracaoIncompletaESemRevisao_DevolveAmbas()
    {
        ConteudoDoModeloInput conteudo = Conteudo() with
        { Paginas = [EntradaDaPaginaDoFormularioDeTeste.Secao("DADOS").ComTitulo("Dados").Construir()] };
        CriarModeloFormularioCommand comando = new("MODELO", new DeclaracaoDoModeloInput(true, null), new DescritivoDoModeloInput("Modelo", null, null), conteudo);
        Result<Guid> resultado = await new CenarioDoHandlerDoModelo().CriarAsync(comando);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("declaracao", ModeloFormularioErrorCodes.DeclaracaoIncompleta),
            ("conteudo.paginas", EstruturaFormularioErrorCodes.BlocoExigidoAusente));
    }
}
