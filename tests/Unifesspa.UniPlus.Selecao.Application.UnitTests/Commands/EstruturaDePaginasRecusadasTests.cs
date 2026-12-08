namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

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
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class EstruturaDePaginasRecusadasTests
{
    [Fact]
    public async Task Handle_ExibicaoMalEscritaESemRevisao_DevolveAmbas()
    {
        PaginaDoFormularioInput pagina = Secao() with { Exibicao = [[new("DADO", "INVALIDO", JsonSerializer.SerializeToElement(true))]] };
        Result resultado = await DefinirAsync([pagina]);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("paginas[0].exibicao[0][0].operador", "CondicaoDnf.OperadorInvalido"),
            ("paginas", EstruturaFormularioErrorCodes.BlocoExigidoAusente));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Handle_CodigoOuOrdemInvalidosESemRevisao_DevolveAmbas(bool codigo)
    {
        PaginaDoFormularioInput pagina = codigo ? Secao() with { Codigo = "invalido" } : Secao() with { Ordem = -1 };
        Result resultado = await DefinirAsync([pagina]);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            codigo ? ("paginas[0].codigo", EstruturaFormularioErrorCodes.PaginaCodigoInvalido) : ("paginas[0].ordem", EstruturaFormularioErrorCodes.PaginaOrdemInvalida),
            ("paginas", EstruturaFormularioErrorCodes.BlocoExigidoAusente));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Ler_SecaoComBlocoOuBlocoNaoAdmitidoETituloVazio_DevolveTodas(bool secao)
    {
        PaginaDoFormularioInput pagina = Secao() with { Tipo = secao ? "SECAO" : "BLOCO", Bloco = "MODALIDADES_CALCULADAS", Apresentacao = new("") };
        PaginasDoFormularioLidas lidas = EscritaDasPaginasDoFormulario.Ler([pagina, Revisao(1)]);
        IEnumerable<FieldError> recusas = lidas.Erros.Concat(EstruturaFormulario.ValidarPaginasLidas(
            new(false, true), [.. lidas.ComoEnviadas.Select(static p => p.NaEstrutura)]));
        recusas.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("paginas[0].apresentacao.titulo", EstruturaFormularioErrorCodes.PaginaTituloInvalido),
            ("paginas[0].bloco", secao ? EstruturaFormularioErrorCodes.SecaoComBloco : EstruturaFormularioErrorCodes.BlocoNaoAdmitido));
    }

    [Fact]
    public async Task Handle_TipoDesconhecidoComOrdemRepetida_DevolveAmbas()
    {
        Result resultado = await DefinirAsync([Secao(), Secao() with { Codigo = "OUTRA", Tipo = "INVALIDO" }]);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("paginas[1].tipo", EstruturaFormularioErrorCodes.TipoDePaginaObrigatorio),
            ("paginas[1].ordem", EstruturaFormularioErrorCodes.PaginaOrdemDuplicada));
    }

    [Fact]
    public async Task Handle_RevisaoAntesDeTipoDesconhecido_DevolveAmbas()
    {
        Result resultado = await DefinirAsync([Revisao(0), Secao() with { Codigo = "OUTRA", Ordem = 1, Tipo = "INVALIDO" }]);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("paginas[1].tipo", EstruturaFormularioErrorCodes.TipoDePaginaObrigatorio),
            ("paginas", EstruturaFormularioErrorCodes.RevisaoEAceiteForaDoFim));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Handle_CodigosInvalidosOuOrdensNegativasIguais_NaoAcrescentaRepeticao(bool codigo)
    {
        PaginaDoFormularioInput primeira = codigo ? Secao() with { Codigo = "invalido" } : Secao() with { Ordem = -1 };
        PaginaDoFormularioInput segunda = codigo ? Secao() with { Codigo = "invalido", Ordem = 1 } : Secao() with { Codigo = "OUTRA", Ordem = -1 };
        Result resultado = await DefinirAsync([primeira, segunda, Revisao(2)]);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            codigo ? ("paginas[0].codigo", EstruturaFormularioErrorCodes.PaginaCodigoInvalido) : ("paginas[0].ordem", EstruturaFormularioErrorCodes.PaginaOrdemInvalida),
            codigo ? ("paginas[1].codigo", EstruturaFormularioErrorCodes.PaginaCodigoInvalido) : ("paginas[1].ordem", EstruturaFormularioErrorCodes.PaginaOrdemInvalida));
    }

    [Fact]
    public async Task Handle_SecaoComBlocoDesconhecido_DevolveSomenteRecusaDaLeitura()
    {
        Result resultado = await DefinirAsync([Secao() with { Bloco = "INVALIDO" }]);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(("paginas[0].bloco", EstruturaFormularioErrorCodes.BlocoNaoAdmitido));
        resultado.Errors.Single().Error.Message.Should().Be(TipoEBlocoDaEntrada.LerBloco("INVALIDO").Error!.Message);
    }

    [Fact]
    public async Task Handle_InscricaoComOrdemNegativa_DevolveRecusaOriginal()
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo", out Guid fase);
        IProcessoSeletivoRepository repositorio = Substitute.For<IProcessoSeletivoRepository>();
        repositorio.ObterParaMutacaoAsync(processo.Id, Arg.Any<CancellationToken>()).Returns(processo);
        Result resultado = await DefinirFormularioCommandHandler.Handle(new(processo.Id, PapelDoFormularioDeTeste.Inscricao.Codigo(), fase, null, true,
            [Secao() with { Ordem = -1 }, Revisao(1)]), repositorio, Substitute.For<IDadoCandidatoReader>(),
            Substitute.For<IModalidadeReader>(), Substitute.For<IUnitOfWork>(), CancellationToken.None);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(("paginas[0].ordem", EstruturaFormularioErrorCodes.PaginaOrdemInvalida));
        resultado.Errors.Single().Error.Message.Should().Be("A ordem da página não pode ser negativa.");
    }

    private static PaginaDoFormularioInput Secao() => EntradaDaPaginaDoFormularioDeTeste.Secao("DADOS", 0).ComTitulo("Dados").Construir();
    private static PaginaDoFormularioInput Revisao(int ordem) => EntradaDaPaginaDoFormularioDeTeste.BlocoDeSistema("REVISAO", ordem, "REVISAO_E_ACEITE").ComTitulo("Revisão").Construir();
    private static Task<Result> DefinirAsync(IReadOnlyList<PaginaDoFormularioInput> paginas)
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo", out Guid fase);
        IProcessoSeletivoRepository repositorio = Substitute.For<IProcessoSeletivoRepository>();
        repositorio.ObterParaMutacaoAsync(processo.Id, Arg.Any<CancellationToken>()).Returns(processo);
        return DefinirFormularioCommandHandler.Handle(new(processo.Id, "HABILITACAO", fase, null, true, paginas), repositorio,
            Substitute.For<IDadoCandidatoReader>(), Substitute.For<IModalidadeReader>(), Substitute.For<IUnitOfWork>(), CancellationToken.None);
    }
}
