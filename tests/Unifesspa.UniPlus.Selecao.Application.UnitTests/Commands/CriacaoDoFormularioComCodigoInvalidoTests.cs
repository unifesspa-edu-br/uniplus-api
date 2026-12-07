namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport.CenariosDeDefinirEtapas;

public sealed class CriacaoDoFormularioComCodigoInvalidoTests
{
    [Fact]
    public async Task Handle_CodigoInvalidoESemRevisaoEAceite_RecusaCodigoEBlocoAusente()
    {
        PaginaDoFormularioInput pagina = EntradaDaPaginaDoFormularioDeTeste.Secao("DADOS").ComTitulo("Dados").Construir();

        Result resultado = await DefinirAsync([pagina]);

        resultado.Errors.Select(static erro => erro.Field).Should().Contain("formularioCodigo");
        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Contain(("paginas", "EstruturaFormulario.BlocoExigidoAusente"));
    }

    [Fact]
    public async Task Handle_CodigoInvalidoEPaginaRecusada_NaoRecusaBlocoAusente()
    {
        PaginaDoFormularioInput pagina = EntradaDaPaginaDoFormularioDeTeste.Secao("DADOS").ComTitulo("").Construir();

        Result resultado = await DefinirAsync([pagina]);

        resultado.Errors.Select(static erro => erro.Field).Should().Contain(["formularioCodigo", "paginas[0].apresentacao.titulo"]);
        resultado.Errors.Should().NotContain(static erro => erro.Error.Code == "EstruturaFormulario.BlocoExigidoAusente");
    }

    [Fact]
    public async Task Handle_CodigoInvalidoESemListaDePaginas_NaoRecusaBlocoAusente()
    {
        Result resultado = await DefinirAsync(null);

        resultado.Errors.Select(static erro => erro.Field).Should().Contain(["formularioCodigo", "paginas"]);
        resultado.Errors.Should().NotContain(static erro => erro.Error.Code == "EstruturaFormulario.BlocoExigidoAusente");
    }

    private static Task<Result> DefinirAsync(IReadOnlyList<PaginaDoFormularioInput>? paginas)
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo de teste", out Guid fase);
        IProcessoSeletivoRepository repository = Substitute.For<IProcessoSeletivoRepository>();
        repository.ObterParaMutacaoAsync(processo.Id, Arg.Any<CancellationToken>()).Returns(processo);
        DefinirFormularioCommand command = new(processo.Id, "inválido", fase, null, true, paginas);
        return DefinirFormularioCommandHandler.Handle(command, repository, Substitute.For<IDadoCandidatoReader>(),
            Substitute.For<IModalidadeReader>(), Substitute.For<IUnitOfWork>(), CancellationToken.None);
    }
}
