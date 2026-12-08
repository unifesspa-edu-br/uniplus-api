namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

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
    public async Task Handle_CodigoInvalidoEPaginaRecusada_RecusaBlocoAusente()
    {
        PaginaDoFormularioInput pagina = EntradaDaPaginaDoFormularioDeTeste.Secao("DADOS").ComTitulo("").Construir();

        Result resultado = await DefinirAsync([pagina]);

        resultado.Errors.Select(static erro => erro.Field).Should().Contain(["formularioCodigo", "paginas[0].apresentacao.titulo"]);
        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Contain(("paginas", "EstruturaFormulario.BlocoExigidoAusente"));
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

    private const string CodigoInvalido = "codigo inválido";

    [Fact]
    public async Task Handle_CodigoInvalidoEDadoDesconhecidoSemBloco_AcumulaTresRecusas()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = new();
        PaginaDoFormularioInput pagina = EntradaDaPaginaDoFormularioDeTeste.Secao("DADOS").ComTitulo("Dados")
            .ExibidaQuando([[new CondicaoPrecondicaoInput("INEXISTENTE", "IGUAL", JsonSerializer.SerializeToElement(true))]]).Construir();
        Result resultado = await CriarAsync(cenario, [pagina], consequencia: null);
        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("formularioCodigo", "FormularioProcesso.CodigoFormatoInvalido"),
            ("paginas[0].exibicao[0][0].dado", "PredicadoDnf.DadoDesconhecido"),
            ("paginas", "EstruturaFormulario.BlocoExigidoAusente"));
    }

    [Fact]
    public async Task Handle_SemBlocoEConsequenciaDesconhecida_AcumulaTresRecusas()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = new();
        Result resultado = await CriarAsync(cenario, [Secao()], consequencia: "INVALIDA");
        resultado.Errors.Select(static erro => erro.Error.Code).Should().Equal(
            "FormularioProcesso.CodigoFormatoInvalido", "FormularioProcesso.ConsequenciaDaFaltaDeEnvioInvalida", "EstruturaFormulario.BlocoExigidoAusente");
        resultado.Errors.Should().OnlyContain(erro => !erro.Error.Message.Contains(CodigoInvalido, StringComparison.Ordinal));
        await cenario.UnitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_PaginaRecusada_NaoRecusaBlocoAusente()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = new();
        Result resultado = await CriarAsync(cenario, [Secao() with { Tipo = "secao" }], "INVALIDA");
        resultado.Errors.Should().Contain(erro => erro.Field == "paginas[0].tipo");
        resultado.Errors.Should().Contain(erro => erro.Field == "consequenciaDaFaltaDeEnvio");
        resultado.Errors.Should().NotContain(erro => erro.Error.Code == "EstruturaFormulario.BlocoExigidoAusente");
    }

    [Fact]
    public async Task Handle_SemPaginas_NaoRecusaBlocoAusente()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = new();
        Result resultado = await CriarAsync(cenario, null, "INVALIDA");
        resultado.Errors.Should().Contain(erro => erro.Field == "paginas");
        resultado.Errors.Should().Contain(erro => erro.Field == "consequenciaDaFaltaDeEnvio");
        resultado.Errors.Should().NotContain(erro => erro.Error.Code == "EstruturaFormulario.BlocoExigidoAusente");
    }

    [Fact]
    public async Task Handle_RecusasIndependentes_DevolveNaOrdem()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = new();
        PaginaDoFormularioInput exibida = EntradaDaPaginaDoFormularioDeTeste.Secao("DADOS").ComTitulo("Dados")
            .ExibidaQuando([[new CondicaoPrecondicaoInput("COR_RACA", "IGUAL", JsonSerializer.SerializeToElement("AMARELA")),
                new CondicaoPrecondicaoInput("INEXISTENTE", "IGUAL", JsonSerializer.SerializeToElement(true))]]).Construir();
        PaginaDoFormularioInput repetida = EntradaDaPaginaDoFormularioDeTeste.Secao("DADOS", 1).ComTitulo("Dados").Construir();
        PaginaDoFormularioInput recusada = EntradaDaPaginaDoFormularioDeTeste.Secao("OUTRA", 2).ComTitulo("Outra").Construir() with { Tipo = "secao" };
        Result resultado = await CriarAsync(cenario, [exibida, repetida, recusada], "INVALIDA", obrigatorio: null, titulo: new string('a', 301), fase: Guid.NewGuid());
        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("formularioCodigo", "FormularioProcesso.CodigoFormatoInvalido"), ("obrigatorio", "uniplus.validacao.obrigatorio"),
            ("paginas[2].tipo", "EstruturaFormulario.TipoDePaginaObrigatorio"),
            ("paginas[0].exibicao[0][1].dado", "PredicadoDnf.DadoDesconhecido"),
            ("consequenciaDaFaltaDeEnvio", "FormularioProcesso.ConsequenciaDaFaltaDeEnvioInvalida"),
            ("titulo", "EstruturaFormulario.TituloTamanho"), ("faseId", "FormularioProcesso.FaseForaDoCronograma"),
            ("paginas[1].codigo", "EstruturaFormulario.PaginaCodigoDuplicado"), (null, "VinculoCatalogo.ValorDesativado"));
    }

    private static PaginaDoFormularioInput Secao() => EntradaDaPaginaDoFormularioDeTeste.Secao("DADOS").ComTitulo("Dados").Construir();

    private static Task<Result> CriarAsync(CenarioDaAplicacaoDoModeloDeFormulario cenario, IReadOnlyList<PaginaDoFormularioInput>? paginas,
        string? consequencia, bool? obrigatorio = true, string? titulo = null, Guid? fase = null)
    {
        IProcessoSeletivoRepository repositorio = Substitute.For<IProcessoSeletivoRepository>();
        repositorio.ObterParaMutacaoAsync(cenario.Processo.Id, Arg.Any<CancellationToken>()).Returns(cenario.Processo);
        return DefinirFormularioCommandHandler.Handle(new(cenario.Processo.Id, CodigoInvalido, fase, titulo, obrigatorio, paginas, consequencia),
            repositorio, cenario.Dados, cenario.Modalidades, cenario.UnitOfWork, CancellationToken.None);
    }
}
