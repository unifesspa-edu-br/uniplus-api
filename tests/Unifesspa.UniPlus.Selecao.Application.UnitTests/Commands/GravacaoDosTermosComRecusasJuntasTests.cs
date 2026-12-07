namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class GravacaoDosTermosComRecusasJuntasTests
{
    [Fact]
    public async Task Handle_FormularioInexistenteSemOutraRecusa_MantemCodigo()
    {
        Result resultado = await GravarAsync("INEXISTENTE", []);
        resultado.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(FormularioProcessoErrorCodes.NaoEncontrado);
    }

    [Fact]
    public async Task Handle_ValorDesativadoEFormularioInexistente_AcumulaEmOrdem()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = CenarioDosTermosDaConvocacao.Cenario();
        TermoExigidoInput termo = TermoComValorDesativado(cenario);
        Result resultado = await GravarNoCenarioAsync(cenario, "INEXISTENTE", [termo]);
        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("termos[0].regras", VinculoCatalogoErrorCodes.ValorDesativado), (null, FormularioProcessoErrorCodes.NaoEncontrado));
    }

    [Fact]
    public async Task Handle_OrdemInvalidaEValorDesativado_ApontaCadaTermo()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = CenarioDosTermosDaConvocacao.Cenario();
        TermoExigidoInput termo = TermoComValorDesativado(cenario);
        TermoExigidoInput primeiro = termo with { Codigo = "PRIMEIRO", Ordem = null };
        Result resultado = await GravarNoCenarioAsync(cenario, "INEXISTENTE", [primeiro, termo with { Ordem = 1 }]);
        resultado.Errors.Should().Contain(erro => erro.Field == "termos[0].ordem");
        resultado.Errors.Should().Contain(erro => erro.Field == "termos[1].regras" && erro.Error.Code == VinculoCatalogoErrorCodes.ValorDesativado);
        resultado.Errors.Should().NotContain(erro => erro.Field == "termos[0].regras" && erro.Error.Code == VinculoCatalogoErrorCodes.ValorDesativado);
    }

    [Fact]
    public async Task Handle_ValorDesativadoEmTermoComLeituraRecusada_NaoConfereVinculo()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = CenarioDosTermosDaConvocacao.Cenario();
        TermoExigidoInput termo = TermoComValorDesativado(cenario);
        Result resultado = await GravarNoCenarioAsync(cenario, "INEXISTENTE", [termo with { Ordem = null }, termo with { Codigo = "OUTRO", Ordem = 1 }]);
        resultado.Errors.Should().Contain(erro => erro.Field == "termos[0].ordem");
        resultado.Errors.Should().ContainSingle(erro => erro.Error.Code == VinculoCatalogoErrorCodes.ValorDesativado)
            .Which.Field.Should().Be("termos[1].regras");
    }

    [Fact]
    public async Task Handle_ValorDesativadoECitacaoPosterior_AcumulaEmOrdem()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = CenarioDosTermosDaConvocacao.Cenario();
        TermoExigidoInput posterior = TermoPosterior(cenario);
        TermoExigidoInput desativado = ComCondicao(posterior, "COR_RACA", "IGUAL", "AMARELA");
        FormularioDeTeste.GarantirFormulario(cenario.Processo, PapelDoFormularioDeTeste.Inscricao);
        Result resultado = await GravarNoCenarioAsync(cenario, "INSCRICAO", [desativado, posterior with { Codigo = "OUTRO", Ordem = 1 }]);
        resultado.Errors.Select(static erro => erro.Error.Code).Should().ContainInOrder(VinculoCatalogoErrorCodes.ValorDesativado, GrafoFormularioErrorCodes.CitaDadoPosterior);
    }

    [Fact]
    public async Task Handle_OperadorIncompativelECitacaoPosteriorNoPredicado_AcumulaAsDuas()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = CenarioDosTermosDaConvocacao.Cenario();
        TermoExigidoInput termo = ComCondicao(TermoPosterior(cenario), "MODALIDADE_CONVOCACAO", "MAIOR_IGUAL", "AC");
        FormularioDeTeste.GarantirFormulario(cenario.Processo, PapelDoFormularioDeTeste.Inscricao);
        Result resultado = await GravarNoCenarioAsync(cenario, "INSCRICAO", [termo]);
        resultado.Errors.Should().Contain(erro => erro.Field == "termos[0].regras.exibicao[0][0].operador");
        resultado.Errors.Should().Contain(erro => erro.Field == "termos[0].regras.exibicao[0][0].dado" && erro.Error.Code == GrafoFormularioErrorCodes.CitaDadoPosterior);
    }

    private static TermoExigidoInput TermoPosterior(CenarioDaAplicacaoDoModeloDeFormulario cenario) =>
        CenarioDosTermosDaConvocacao.ModeloComTermo(cenario, PapelDoFormularioDeTeste.Inscricao).Conteudo.Termos![0];

    private static TermoExigidoInput TermoComValorDesativado(CenarioDaAplicacaoDoModeloDeFormulario cenario) =>
        ComCondicao(TermoPosterior(cenario), "COR_RACA", "IGUAL", "AMARELA");

    private static TermoExigidoInput ComCondicao(TermoExigidoInput termo, string dado, string operador, string valor) =>
        termo with { Regras = termo.Regras! with { Exibicao = [[new CondicaoPrecondicaoInput(dado, operador, JsonSerializer.SerializeToElement(valor))]] } };

    private static Task<Result> GravarNoCenarioAsync(CenarioDaAplicacaoDoModeloDeFormulario cenario, string codigo, IReadOnlyList<TermoExigidoInput> termos)
    {
        IProcessoSeletivoRepository repositorio = Substitute.For<IProcessoSeletivoRepository>();
        repositorio.ObterParaMutacaoAsync(cenario.Processo.Id, Arg.Any<CancellationToken>()).Returns(cenario.Processo);
        return DefinirTermosDoFormularioCommandHandler.Handle(new(cenario.Processo.Id, codigo, termos), repositorio,
            cenario.Dados, cenario.Modalidades, cenario.Termos, cenario.UnitOfWork, CancellationToken.None);
    }
    [Fact]
    public async Task Handle_ListaAusenteEFormularioInexistente_AcumulaRecusasEmOrdem()
    {
        Result resultado = await GravarAsync("INEXISTENTE", null);

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("termos", TermoExigidoFormularioErrorCodes.EntradaMalformada),
            (null, FormularioProcessoErrorCodes.NaoEncontrado));
    }

    [Fact]
    public async Task Handle_CodigoForaDoFormatoETermoSemRegras_AcumulaRecusasEmOrdem()
    {
        TermoExigidoInput termo = new("TERMO", 0, null, null);

        Result resultado = await GravarAsync("codigo inválido", [termo]);

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("termos[0].regras.obrigatoriedade", TermoExigidoFormularioErrorCodes.ObrigatoriedadeInvalida),
            (null, FormularioProcessoErrorCodes.NaoEncontrado));
        resultado.Errors.Should().OnlyContain(static erro => !erro.Error.Message.Contains("codigo inválido", StringComparison.Ordinal));
    }

    private static async Task<Result> GravarAsync(string codigo, IReadOnlyList<TermoExigidoInput>? termos)
    {
        ProcessoSeletivo processo = ApoioDaCascataDeRemanejamento.NovoProcesso();
        IProcessoSeletivoRepository repositorio = Substitute.For<IProcessoSeletivoRepository>();
        repositorio.ObterParaMutacaoAsync(processo.Id, Arg.Any<CancellationToken>()).Returns(processo);
        return await DefinirTermosDoFormularioCommandHandler.Handle(
            new(processo.Id, codigo, termos), repositorio, Substitute.For<IDadoCandidatoReader>(),
            Substitute.For<IModalidadeReader>(), Substitute.For<ITermoConsentimentoReader>(),
            Substitute.For<IUnitOfWork>(), CancellationToken.None);
    }
}
