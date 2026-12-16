namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Publicacoes.Contracts;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.FasesDoCronogramaDeTeste;
using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.PublicacaoDeTeste;
using static Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport.CenariosDeDefinirEtapas;

/// <summary>A forma de abertura do recurso da etapa é opcional e entra na gravação integral: a omitida retira a declaração, o código desconhecido é recusado no campo do recurso e acumula com as demais recusas.</summary>
public sealed class FormaDeAberturaDoRecursoDaEtapaTests
{
    private const string Codigo = "RESULTADO_PRELIMINAR_CONSOLIDADO";
    private const string Campo = "etapas[0].recursos[0].formaDeAberturaDoRecurso";

    private static EtapaProcessoInput Etapa(string? forma, decimal prazo = 2m, Guid? id = null) => new(
        "Prova Objetiva", CaraterEtapa.Classificatoria.Codigo(), TipoProvaObjetivaOrigemId, 1, 1m, null, id,
        Produtos: [new ProdutoDaEtapaInput(AtoDaClassificacao, "PRELIMINAR"), new ProdutoDaEtapaInput(AtoDaClassificacao, "DEFINITIVO")],
        Bancas: [],
        Recursos:
        [
            new RecursoDaEtapaInput(
                RegraDePrazoDoRecurso.ContadoDaPublicacaoDoAto.Codigo(), "v1", prazo, "DIAS_UTEIS",
                false, "SEM_EFEITO_SUSPENSIVO", AtoDaClassificacao, "TODOS_OS_PARTICIPANTES_DO_ATO", FormaDeAberturaDoRecurso: forma),
        ], CondicaoDoPublico: PublicoAmplaConcorrencia());

    private static IProcessoSeletivoRepository RepositorioDe(ProcessoSeletivo processo)
    {
        IProcessoSeletivoRepository repository = Substitute.For<IProcessoSeletivoRepository>();
        repository.ObterParaMutacaoAsync(processo.Id, Arg.Any<CancellationToken>()).Returns(processo);
        return repository;
    }

    private static Task<Result> Gravar(ProcessoSeletivo processo, IProcessoSeletivoRepository repository, EtapaProcessoInput etapa)
    {
        ITipoAtoPublicadoReader atos = Substitute.For<ITipoAtoPublicadoReader>();
        atos.ObterVigenteAsync(AtoDaClassificacao, Arg.Any<DateOnly>(), Arg.Any<CancellationToken>()).Returns(TipoAtoDaClassificacao());
        RegraCatalogo prazo = RegraDePrazoDeRecurso();
        IRegraCatalogoReader catalogo = Substitute.For<IRegraCatalogoReader>();
        catalogo.ObterAsync(prazo.Codigo, prazo.Versao, Arg.Any<CancellationToken>()).Returns(prazo);

        return Executar(
            new DefinirEtapasCommand(processo.Id, [etapa]), repository, Substitute.For<IUnitOfWork>(), cadastros: new(Regras: catalogo, Atos: atos));
    }

    private static (string? Campo, string Codigo)[] Recusas(Result resultado) =>
        [.. resultado.Errors.Select(static e => (e.Field, e.Error.Code))];

    [Fact(DisplayName = "O código oficial grava a forma e a leitura a devolve com código e rótulo")]
    public async Task Handle_CodigoOficial_GravaEDevolve()
    {
        ProcessoSeletivo processo = ProcessoSemEtapas();

        Result resultado = await Gravar(processo, RepositorioDe(processo), Etapa(Codigo));

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        CodigoComRotulo<FormaDeAberturaDoRecurso> forma = ApoioDaProjecaoDasBancas.ProjetarEtapa(processo.Etapas.Single()).Publicacoes.Recursos.Single().Parametros.FormaDeAberturaDoRecurso!;
        (forma.Codigo, forma.Rotulo).Should().Be((Codigo, "Resultado preliminar consolidado"));
    }

    [Fact(DisplayName = "O código oficial grava a forma e a leitura a devolve com código e rótulo")]
    public async Task Handle_CodigoOficial_GravaEDevolve_PorBanca()
    {
        ProcessoSeletivo processo = ProcessoSemEtapas();

        Result resultado = await Gravar(processo, RepositorioDe(processo), Etapa("RESULTADO_POR_BANCA"));

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        CodigoComRotulo<FormaDeAberturaDoRecurso> forma = ApoioDaProjecaoDasBancas.ProjetarEtapa(processo.Etapas.Single()).Publicacoes.Recursos.Single().Parametros.FormaDeAberturaDoRecurso!;
        (forma.Codigo, forma.Rotulo).Should().Be(("RESULTADO_POR_BANCA", "Resultado por banca"));
    }

    [Fact(DisplayName = "O código devolvido pela leitura, reenviado na gravação seguinte, mantém a mesma forma na mesma etapa")]
    public async Task Handle_IdaEVolta_MantemAForma()
    {
        ProcessoSeletivo processo = ProcessoSemEtapas();
        IProcessoSeletivoRepository repository = RepositorioDe(processo);
        (await Gravar(processo, repository, Etapa(Codigo))).IsSuccess.Should().BeTrue();
        EtapaProcesso etapa = processo.Etapas.Single();
        string devolvido = ApoioDaProjecaoDasBancas.ProjetarEtapa(etapa).Publicacoes.Recursos.Single().Parametros.FormaDeAberturaDoRecurso!.Codigo;

        Result resultado = await Gravar(processo, repository, Etapa(devolvido, id: etapa.Id));

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        processo.Etapas.Single().Recursos.Single().Parametros.FormaDeAbertura.Should().Be(FormaDeAberturaDoRecurso.ResultadoPreliminarConsolidado);
    }

    [Fact(DisplayName = "O código devolvido pela leitura, reenviado na gravação seguinte, mantém a mesma forma na mesma etapa")]
    public async Task Handle_IdaEVolta_MantemAForma_PorBanca()
    {
        ProcessoSeletivo processo = ProcessoSemEtapas();
        IProcessoSeletivoRepository repository = RepositorioDe(processo);
        (await Gravar(processo, repository, Etapa("RESULTADO_POR_BANCA"))).IsSuccess.Should().BeTrue();
        EtapaProcesso etapa = processo.Etapas.Single();
        string devolvido = ApoioDaProjecaoDasBancas.ProjetarEtapa(etapa).Publicacoes.Recursos.Single().Parametros.FormaDeAberturaDoRecurso!.Codigo;

        Result resultado = await Gravar(processo, repository, Etapa(devolvido, id: etapa.Id));

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        processo.Etapas.Single().Recursos.Single().Parametros.FormaDeAbertura.Should().Be(FormaDeAberturaDoRecurso.ResultadoPorBanca);
    }

    [Fact(DisplayName = "A etapa sem a forma grava sem ela, e a gravação seguinte sem a forma retira a declaração")]
    public async Task Handle_AusenteOuOmitida_FicaSemForma()
    {
        ProcessoSeletivo processo = ProcessoSemEtapas();
        IProcessoSeletivoRepository repository = RepositorioDe(processo);
        (await Gravar(processo, repository, Etapa(null))).IsSuccess.Should().BeTrue();
        processo.Etapas.Single().Recursos.Single().Parametros.FormaDeAbertura.Should().BeNull();
        EtapaProcesso etapa = processo.Etapas.Single();
        (await Gravar(processo, repository, Etapa(Codigo, id: etapa.Id))).IsSuccess.Should().BeTrue();

        Result resultado = await Gravar(processo, repository, Etapa(null, id: etapa.Id));

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        processo.Etapas.Single().Recursos.Single().Parametros.FormaDeAbertura.Should().BeNull();
    }

    [Theory(DisplayName = "O código desconhecido é recusado no campo do recurso, citando o valor")]
    [InlineData("OUTRA_FORMA")]
    public async Task Handle_Desconhecido_Recusa(string forma)
    {
        ProcessoSeletivo processo = ProcessoSemEtapas();

        Result resultado = await Gravar(processo, RepositorioDe(processo), Etapa(forma));

        Recusas(resultado).Should().Equal((Campo, AberturaDoRecursoErrorCodes.FormaDeAberturaDesconhecida));
        resultado.Errors.Single().Error.Message.Should().Contain($"\"{forma}\"");
    }

    [Fact(DisplayName = "A forma desconhecida acumula com as demais recusas do recurso, depois delas")]
    public async Task Handle_DesconhecidaEPrazoInvalido_AcumulaNaOrdem()
    {
        ProcessoSeletivo processo = ProcessoSemEtapas();

        Result resultado = await Gravar(processo, RepositorioDe(processo), Etapa("OUTRA_FORMA", prazo: 0m));

        Recusas(resultado).Should().Equal(
            ("etapas[0].recursos[0].prazoValor", "RecursoDaEtapa.PrazoNaoPositivo"),
            (Campo, AberturaDoRecursoErrorCodes.FormaDeAberturaDesconhecida));
    }
}
