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
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ApoioDaColetaDeDados;

public sealed class CitacoesDasPaginasParciaisTests
{
    [Theory]
    [InlineData(false, "BAIXA_RENDA", true)]
    [InlineData(true, "BAIXA_RENDA", true)]
    [InlineData(true, "FAIXA_ETARIA", 18)]
    public async Task Handle_PaginaRecusadaEOutraCitaDadoNaoConhecido_ApontaPosicaoOriginal(bool existente, string dado, object valor)
    {
        ProcessoSeletivo processo = existente ? ProcessoEmRascunho() : ProcessoSeletivoConformeBuilder.Criar("Processo", out _);
        PaginaDoFormularioInput invalida = Secao("DADOS", 0) with { Tipo = "secao" };
        PaginaDoFormularioInput citacao = Secao("DADOS", 1) with { Exibicao = [[Condicao(dado, "IGUAL", valor)]] };

        Result resultado = await DefinirAsync(processo, [invalida, citacao]);

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("paginas[0].tipo", EstruturaFormularioErrorCodes.TipoDePaginaObrigatorio),
            ("paginas[1].codigo", EstruturaFormularioErrorCodes.PaginaCodigoDuplicado),
            ("paginas[1].exibicao[0][0].dado", "GrafoFormulario.CitaDadoNaoConhecido"));
    }

    [Fact]
    public async Task Handle_PaginaRecusadaEOutraCitaDadoConhecido_NaoCriaRecusaFalsa()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        DadoColetadoInput item = EntradaDoDadoColetadoDeTeste.Coletando("BAIXA_RENDA").ComRotulo("Renda").ComObrigatoriedade("NUNCA").Construir();
        (await DefinirNaHabilitacaoAsync(processo, [item])).IsSuccess.Should().BeTrue();
        PaginaDoFormularioInput invalida = Secao("OUTRA", 0) with { Tipo = "secao" };
        PaginaDoFormularioInput citacao = Secao("DADOS", 1) with { Exibicao = [[Condicao("BAIXA_RENDA", "IGUAL", true)]] };

        Result resultado = await DefinirAsync(processo, [invalida, citacao]);

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(("paginas[0].tipo", EstruturaFormularioErrorCodes.TipoDePaginaObrigatorio));
    }

    [Theory]
    [InlineData("invalido")]
    [InlineData("ausente")]
    [InlineData("nulo")]
    public async Task Handle_PaginaSemCodigoConhecidoEFormularioComItem_RecusaApenasCamposInformados(string caso)
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        DadoColetadoInput item = EntradaDoDadoColetadoDeTeste.Coletando("BAIXA_RENDA").ComRotulo("Renda").NaSecao("DADOS").ComObrigatoriedade("NUNCA").Construir();
        (await DefinirNaHabilitacaoAsync(processo, [item])).IsSuccess.Should().BeTrue();
        PaginaDoFormularioInput? pagina = caso == "nulo" ? null : Secao("DADOS", 0) with { Codigo = caso == "ausente" ? null! : "pagina ruim", Apresentacao = Secao("DADOS", 0).Apresentacao! with { Titulo = "" } };
        Result resultado = await DefinirAsync(processo, [pagina!], null);
        (string?, string)[] esperadas = caso == "nulo" ? new (string?, string)[] { ("obrigatorio", CodigosDeValidacao.Obrigatorio), ("paginas[0]", EstruturaFormularioErrorCodes.PaginaCodigoInvalido) }
            : new (string?, string)[] { ("obrigatorio", CodigosDeValidacao.Obrigatorio), ("paginas[0].codigo", EstruturaFormularioErrorCodes.PaginaCodigoInvalido), ("paginas[0].apresentacao.titulo", EstruturaFormularioErrorCodes.PaginaTituloInvalido), ("paginas", EstruturaFormularioErrorCodes.BlocoExigidoAusente) };
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(esperadas);
    }

    private static PaginaDoFormularioInput Secao(string codigo, int ordem) =>
        EntradaDaPaginaDoFormularioDeTeste.Secao(codigo, ordem).ComTitulo("Dados").Construir();

    private static Task<Result> DefinirAsync(ProcessoSeletivo processo, PaginaDoFormularioInput[] paginas, bool? obrigatorio = true)
    {
        IProcessoSeletivoRepository repository = Substitute.For<IProcessoSeletivoRepository>();
        repository.ObterParaMutacaoAsync(processo.Id, Arg.Any<CancellationToken>()).Returns(processo);
        IDadoCandidatoReader reader = Substitute.For<IDadoCandidatoReader>();
        reader.ListarAsync(Arg.Any<CancellationToken>()).Returns(CatalogoDoConjuntoBasico.Com(VocabularioSeed()));
        return DefinirFormularioCommandHandler.Handle(new(processo.Id, FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Habilitacao).Valor, null, null, obrigatorio, paginas),
            repository, reader, Substitute.For<IModalidadeReader>(), Substitute.For<IUnitOfWork>(), CancellationToken.None);
    }
}
