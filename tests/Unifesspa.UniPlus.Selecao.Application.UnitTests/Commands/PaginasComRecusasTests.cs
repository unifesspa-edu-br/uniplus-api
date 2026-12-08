namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class PaginasComRecusasTests
{
    [Fact]
    public async Task Handle_TituloRecusadoESemRevisao_RetornaAsDuasRecusas()
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo", out Guid fase);
        IProcessoSeletivoRepository repositorio = Substitute.For<IProcessoSeletivoRepository>();
        repositorio.ObterParaMutacaoAsync(processo.Id, Arg.Any<CancellationToken>()).Returns(processo);
        IUnitOfWork unidade = Substitute.For<IUnitOfWork>();
        DefinirFormularioCommand pedido = new(processo.Id, PapelDoFormularioDeTeste.Habilitacao.Codigo(), fase, null, true,
            [EntradaDaPaginaDoFormularioDeTeste.Secao("DADOS", 0).ComTitulo("").Construir()]);

        Result resultado = await DefinirFormularioCommandHandler.Handle(pedido, repositorio, Substitute.For<IDadoCandidatoReader>(),
            Substitute.For<IModalidadeReader>(), unidade, CancellationToken.None);

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("paginas[0].apresentacao.titulo", EstruturaFormularioErrorCodes.PaginaTituloInvalido),
            ("paginas", EstruturaFormularioErrorCodes.BlocoExigidoAusente));
        await unidade.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_RevisaoComTituloRecusado_NaoRecusaFaltaDoBloco()
    {
        Result resultado = await DefinirAsync("HABILITACAO", [Revisao(0) with { Apresentacao = new("") }]);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("paginas[0].apresentacao.titulo", EstruturaFormularioErrorCodes.PaginaTituloInvalido));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Handle_TipoOuBlocoDesconhecido_NaoConfereFaltaDoBloco(bool tipo)
    {
        PaginaDoFormularioInput pagina = Secao() with { Tipo = tipo ? "INVALIDO" : "BLOCO", Bloco = tipo ? null : "INVALIDO" };
        Result resultado = await DefinirAsync("HABILITACAO", [pagina]);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(tipo
            ? ("paginas[0].tipo", EstruturaFormularioErrorCodes.TipoDePaginaObrigatorio)
            : ("paginas[0].bloco", EstruturaFormularioErrorCodes.BlocoNaoAdmitido));
    }

    [Fact]
    public async Task Handle_TituloRecusadoERevisaoForaDoFim_RetornaAsDuasRecusas()
    {
        Result resultado = await DefinirAsync("HABILITACAO", [Revisao(0), Secao() with { Ordem = 1, Apresentacao = new("") }]);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("paginas[1].apresentacao.titulo", EstruturaFormularioErrorCodes.PaginaTituloInvalido),
            ("paginas", EstruturaFormularioErrorCodes.RevisaoEAceiteForaDoFim));
    }

    [Fact]
    public async Task Handle_SegundaRevisaoComTituloRecusado_RetornaRepeticao()
    {
        Result resultado = await DefinirAsync("HABILITACAO", [Revisao(0), Revisao(1) with { Codigo = "OUTRA", Apresentacao = new("") }]);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("paginas[1].apresentacao.titulo", EstruturaFormularioErrorCodes.PaginaTituloInvalido),
            ("paginas[1].bloco", EstruturaFormularioErrorCodes.BlocoRepetido));
    }

    [Fact]
    public async Task Handle_SemRevisao_RetornaRecusaExistente()
    {
        Result resultado = await DefinirAsync("HABILITACAO", [Secao()]);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("paginas", EstruturaFormularioErrorCodes.BlocoExigidoAusente));
    }

    private static PaginaDoFormularioInput Secao() => EntradaDaPaginaDoFormularioDeTeste.Secao("DADOS", 0).ComTitulo("Dados").Construir();

    private static PaginaDoFormularioInput Revisao(int ordem) =>
        EntradaDaPaginaDoFormularioDeTeste.BlocoDeSistema("REVISAO", ordem, "REVISAO_E_ACEITE").ComTitulo("Revisão").Construir();

    private static Task<Result> DefinirAsync(string codigo, IReadOnlyList<PaginaDoFormularioInput> paginas)
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo", out Guid fase);
        IProcessoSeletivoRepository repositorio = Substitute.For<IProcessoSeletivoRepository>();
        repositorio.ObterParaMutacaoAsync(processo.Id, Arg.Any<CancellationToken>()).Returns(processo);
        return DefinirFormularioCommandHandler.Handle(new(processo.Id, codigo, fase, null, true, paginas), repositorio,
            Substitute.For<IDadoCandidatoReader>(), Substitute.For<IModalidadeReader>(), Substitute.For<IUnitOfWork>(), CancellationToken.None);
    }
}
