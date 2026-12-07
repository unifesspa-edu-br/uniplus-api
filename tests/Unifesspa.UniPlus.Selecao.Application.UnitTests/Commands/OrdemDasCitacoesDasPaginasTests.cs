namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class OrdemDasCitacoesDasPaginasTests
{
    [Fact]
    public async Task Handle_PaginaRecusadaAntesDaMontada_OrdenaCitacoesPelaEntrada()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = CenarioDosTermosDaConvocacao.Cenario();
        ModeloFormularioView modelo = CenarioDaAplicacaoDoModeloDeFormulario.Modelo(PapelDoFormularioDeTeste.Inscricao, []);
        (await cenario.AplicarAsync(PapelDoFormularioDeTeste.Inscricao, modelo)).IsSuccess.Should().BeTrue();
        CondicaoPrecondicaoInput condicao = new("MODALIDADE_CONVOCACAO", "IGUAL", JsonSerializer.SerializeToElement("AC"));
        PaginaDoFormularioInput pagina = modelo.Conteudo.Paginas![0] with { Exibicao = [[condicao]] };
        IProcessoSeletivoRepository repositorio = Substitute.For<IProcessoSeletivoRepository>();
        repositorio.ObterParaMutacaoAsync(cenario.Processo.Id, Arg.Any<CancellationToken>()).Returns(cenario.Processo);
        Result resultado = await DefinirFormularioCommandHandler.Handle(new(cenario.Processo.Id, "INSCRICAO", cenario.Processo.FormularioDe(PapelDoFormularioDeTeste.Inscricao)!.FaseId,
            null, true, [pagina with { Tipo = "invalido" }, pagina with { Codigo = "OUTRA", Ordem = 1 }, modelo.Conteudo.Paginas[1] with { Ordem = 2 }]),
            repositorio, cenario.Dados, cenario.Modalidades, cenario.UnitOfWork, CancellationToken.None);
        resultado.Errors.Should().Contain(erro => erro.Field == "paginas[0].tipo");
        resultado.Errors.Where(erro => erro.Error.Code == GrafoFormularioErrorCodes.CitaDadoPosterior).Select(erro => erro.Field)
            .Should().Equal("paginas[0].exibicao[0][0].dado", "paginas[1].exibicao[0][0].dado");
    }

    [Fact]
    public async Task Handle_CriacaoComPaginaNaoMontada_ConfereCitacao()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = CenarioDosTermosDaConvocacao.Cenario();
        ModeloFormularioView modelo = CenarioDaAplicacaoDoModeloDeFormulario.Modelo(PapelDoFormularioDeTeste.Inscricao, []);
        FormularioDeTeste.GarantirFormulario(cenario.Processo, PapelDoFormularioDeTeste.Inscricao);
        Guid? fase = cenario.Processo.FormularioDe(PapelDoFormularioDeTeste.Inscricao)!.FaseId;
        cenario.Processo.RemoverFormulario(PapelDoFormularioDeTeste.Inscricao).IsSuccess.Should().BeTrue();
        CondicaoPrecondicaoInput condicao = new("MODALIDADE_CONVOCACAO", "IGUAL", JsonSerializer.SerializeToElement("AC"));
        PaginaDoFormularioInput pagina = modelo.Conteudo.Paginas![0] with { Exibicao = [[condicao]], Tipo = "invalido" };
        IProcessoSeletivoRepository repositorio = Substitute.For<IProcessoSeletivoRepository>();
        repositorio.ObterParaMutacaoAsync(cenario.Processo.Id, Arg.Any<CancellationToken>()).Returns(cenario.Processo);
        Result resultado = await DefinirFormularioCommandHandler.Handle(new(cenario.Processo.Id, "INSCRICAO", fase,
            null, true, [pagina]), repositorio, cenario.Dados, cenario.Modalidades, cenario.UnitOfWork, CancellationToken.None);
        resultado.Errors.Should().Contain(erro => erro.Field == "paginas[0].tipo");
        resultado.Errors.Should().Contain(erro => erro.Field == "paginas[0].exibicao[0][0].dado" && erro.Error.Code == GrafoFormularioErrorCodes.CitaDadoPosterior);
    }

}
