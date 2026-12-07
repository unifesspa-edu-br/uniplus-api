namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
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
    private static readonly (string?, string)[] RecusasCompletas = [
        ("termos[0].codigo", TermoFormularioErrorCodes.CodigoFormatoInvalido),
        ("termos[1].ordem", TermoFormularioErrorCodes.OrdemInvalida),
        ("termos[0].regras.exibicao[0][0].operador", PredicadoDnfErrorCodes.OperadorIncompativelComDominio),
        ("termos[1].termo.versaoId", TermoExigidoFormularioErrorCodes.VersaoNaoEncontrada),
        ("termos[1].regras", VinculoCatalogoErrorCodes.ValorDesativado),
        ("termos[2].ordem", TermoFormularioErrorCodes.OrdemDuplicada),
        ("termos[3].codigo", TermoFormularioErrorCodes.CodigoDuplicado),
        ("termos[3].ordem", TermoFormularioErrorCodes.OrdemDuplicada),
        (null, FormularioProcessoErrorCodes.NaoEncontrado)];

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
        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("termos[0].ordem", CodigosDeValidacao.Obrigatorio),
            ("termos[0].regras", VinculoCatalogoErrorCodes.ValorDesativado),
            ("termos[1].regras", VinculoCatalogoErrorCodes.ValorDesativado),
            (null, FormularioProcessoErrorCodes.NaoEncontrado));
    }

    [Fact]
    public async Task Handle_ObrigatoriedadeAusenteEValorDesativado_RecusaAmbos()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = CenarioDosTermosDaConvocacao.Cenario();
        TermoExigidoInput termo = TermoComValorDesativado(cenario);
        Result resultado = await GravarNoCenarioAsync(cenario, "INEXISTENTE", [termo with { Regras = termo.Regras! with { Obrigatoriedade = null } }, termo with { Codigo = "OUTRO", Ordem = 1 }]);
        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("termos[0].regras.obrigatoriedade", TermoExigidoFormularioErrorCodes.ObrigatoriedadeInvalida),
            ("termos[0].regras", VinculoCatalogoErrorCodes.ValorDesativado),
            ("termos[1].regras", VinculoCatalogoErrorCodes.ValorDesativado),
            (null, FormularioProcessoErrorCodes.NaoEncontrado));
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

    [Fact]
    public async Task Handle_CodigoInvalidoEOperadorIncompativel_RecusaAmbos()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = CenarioDosTermosDaConvocacao.Cenario();
        TermoExigidoInput termo = ComCondicao(TermoPosterior(cenario), "MODALIDADE_CONVOCACAO", "MAIOR_IGUAL", "AC") with { Codigo = "inválido" };
        Result resultado = await GravarNoCenarioAsync(cenario, "INEXISTENTE", [termo]);
        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("termos[0].codigo", TermoFormularioErrorCodes.CodigoFormatoInvalido),
            ("termos[0].regras.exibicao[0][0].operador", PredicadoDnfErrorCodes.OperadorIncompativelComDominio),
            (null, FormularioProcessoErrorCodes.NaoEncontrado));
    }

    [Fact]
    public async Task Handle_CodigoInvalidoECitacaoPosterior_RecusaAmbos()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = CenarioDosTermosDaConvocacao.Cenario();
        TermoExigidoInput termo = TermoPosterior(cenario) with { Codigo = "inválido" };
        FormularioDeTeste.GarantirFormulario(cenario.Processo, PapelDoFormularioDeTeste.Inscricao);
        Result resultado = await GravarNoCenarioAsync(cenario, "INSCRICAO", [termo]);
        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("termos[0].codigo", TermoFormularioErrorCodes.CodigoFormatoInvalido),
            ("termos[0].regras.exibicao[0][0].dado", GrafoFormularioErrorCodes.CitaDadoPosterior));
    }

    [Fact]
    public async Task Handle_OrdemAusenteECitacaoPosterior_RecusaAmbos()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = CenarioDosTermosDaConvocacao.Cenario();
        TermoExigidoInput termo = TermoPosterior(cenario) with { Ordem = null };
        FormularioDeTeste.GarantirFormulario(cenario.Processo, PapelDoFormularioDeTeste.Inscricao);
        Result resultado = await GravarNoCenarioAsync(cenario, "INSCRICAO", [termo]);
        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("termos[0].ordem", CodigosDeValidacao.Obrigatorio),
            ("termos[0].regras.exibicao[0][0].dado", GrafoFormularioErrorCodes.CitaDadoPosterior));
    }

    [Fact]
    public async Task Handle_ObrigatoriedadeAusenteECitacaoPosterior_RecusaAmbos()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = CenarioDosTermosDaConvocacao.Cenario();
        TermoExigidoInput termo = TermoPosterior(cenario);
        termo = termo with { Regras = termo.Regras! with { Obrigatoriedade = null } };
        FormularioDeTeste.GarantirFormulario(cenario.Processo, PapelDoFormularioDeTeste.Inscricao);
        Result resultado = await GravarNoCenarioAsync(cenario, "INSCRICAO", [termo]);
        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("termos[0].regras.obrigatoriedade", TermoExigidoFormularioErrorCodes.ObrigatoriedadeInvalida),
            ("termos[0].regras.exibicao[0][0].dado", GrafoFormularioErrorCodes.CitaDadoPosterior));
    }

    [Fact]
    public async Task Handle_OrdemRepetidaEVersaoInexistente_RecusaAmbas()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = CenarioDosTermosDaConvocacao.Cenario();
        TermoExigidoInput termo = TermoPosterior(cenario);
        Result resultado = await GravarNoCenarioAsync(cenario, "INEXISTENTE", [termo, termo with { Codigo = "OUTRO", Termo = null }]);
        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("termos[1].termo.versaoId", TermoExigidoFormularioErrorCodes.VersaoNaoEncontrada),
            ("termos[1].ordem", TermoFormularioErrorCodes.OrdemDuplicada),
            (null, FormularioProcessoErrorCodes.NaoEncontrado));
    }

    [Fact]
    public async Task Handle_OrdemInvalidaEValorDesativadoNoMesmoTermo_RecusaAmbos()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = CenarioDosTermosDaConvocacao.Cenario();
        TermoExigidoInput termo = TermoComValorDesativado(cenario) with { Ordem = -1 };
        Result resultado = await GravarNoCenarioAsync(cenario, "INEXISTENTE", [termo]);
        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("termos[0].ordem", TermoFormularioErrorCodes.OrdemInvalida),
            ("termos[0].regras", VinculoCatalogoErrorCodes.ValorDesativado),
            (null, FormularioProcessoErrorCodes.NaoEncontrado));
    }

    [Fact]
    public async Task Handle_TodasAsRecusasDaGravacao_DevolveSequenciaCompleta()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = CenarioDosTermosDaConvocacao.Cenario();
        TermoExigidoInput termo = TermoPosterior(cenario);
        TermoExigidoInput invalido = ComCondicao(termo, "MODALIDADE_CONVOCACAO", "MAIOR_IGUAL", "AC") with { Codigo = "inválido" };
        TermoExigidoInput desativado = ComCondicao(termo, "COR_RACA", "IGUAL", "AMARELA") with { Codigo = "OUTRO", Ordem = -1, Termo = null };
        Result resultado = await GravarNoCenarioAsync(cenario, "INEXISTENTE", [invalido, desativado, termo, termo]);
        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(RecusasCompletas);
    }

    [Fact]
    public async Task Handle_TipoDesconhecidoEOperadorIncompativelNaExibicao_RecusaAmbos()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = CenarioDosTermosDaConvocacao.Cenario();
        TermoExigidoInput termo = ComCondicao(TermoPosterior(cenario), "MODALIDADE_CONVOCACAO", "MAIOR_IGUAL", "AC");
        termo = termo with { Regras = termo.Regras! with { Obrigatoriedade = new("TALVEZ", null) } };
        Result resultado = await GravarNoCenarioAsync(cenario, "INEXISTENTE", [termo]);
        resultado.Errors.Should().Contain(erro => erro.Field == "termos[0].regras.obrigatoriedade" && erro.Error.Code == TermoExigidoFormularioErrorCodes.ObrigatoriedadeInvalida);
        resultado.Errors.Should().Contain(erro => erro.Field == "termos[0].regras.exibicao[0][0].operador" && erro.Error.Code == PredicadoDnfErrorCodes.OperadorIncompativelComDominio);
    }

    [Fact]
    public async Task Handle_ExibicaoMalformadaEPredicadoIncompativel_RecusaAmbos()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = CenarioDosTermosDaConvocacao.Cenario();
        TermoExigidoInput termo = ComCondicao(TermoPosterior(cenario), "MODALIDADE_CONVOCACAO", "DESCONHECIDO", "AC");
        CondicaoPrecondicaoInput[][] predicado = new[] { new[] { new CondicaoPrecondicaoInput("MODALIDADE_CONVOCACAO", "MAIOR_IGUAL", JsonSerializer.SerializeToElement("AC")) } };
        termo = termo with { Regras = termo.Regras! with { Obrigatoriedade = new("QUANDO", predicado) } };
        Result resultado = await GravarNoCenarioAsync(cenario, "INEXISTENTE", [termo]);
        resultado.Errors.Should().Contain(erro => erro.Field == "termos[0].regras.exibicao[0][0].operador" && erro.Error.Code == "CondicaoDnf.OperadorInvalido");
        resultado.Errors.Should().Contain(erro => erro.Field == "termos[0].regras.obrigatoriedade.predicado[0][0].operador" && erro.Error.Code == PredicadoDnfErrorCodes.OperadorIncompativelComDominio);
    }

    [Fact]
    public async Task Handle_ExibicaoComDuasCondicoesMalformadas_RecusaCadaPosicao()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = CenarioDosTermosDaConvocacao.Cenario();
        TermoExigidoInput termo = TermoPosterior(cenario);
        CondicaoPrecondicaoInput condicao = new("MODALIDADE_CONVOCACAO", "DESCONHECIDO", JsonSerializer.SerializeToElement("AC"));
        termo = termo with { Regras = termo.Regras! with { Exibicao = [[condicao, condicao]] } };
        Result resultado = await GravarNoCenarioAsync(cenario, "INEXISTENTE", [termo]);
        resultado.Errors.Where(erro => erro.Error.Code == "CondicaoDnf.OperadorInvalido").Select(erro => erro.Field).Should().Equal(
            "termos[0].regras.exibicao[0][0].operador", "termos[0].regras.exibicao[0][1].operador");
    }

    [Fact]
    public async Task Handle_TipoDesconhecidoEPredicadoMalformado_RecusaAmbos()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = CenarioDosTermosDaConvocacao.Cenario();
        TermoExigidoInput termo = TermoPosterior(cenario);
        CondicaoPrecondicaoInput[][] predicado = new[] { new[] { new CondicaoPrecondicaoInput("MODALIDADE_CONVOCACAO", "DESCONHECIDO", JsonSerializer.SerializeToElement("AC")) } };
        termo = termo with { Regras = termo.Regras! with { Obrigatoriedade = new("TALVEZ", predicado) } };
        Result resultado = await GravarNoCenarioAsync(cenario, "INEXISTENTE", [termo]);
        resultado.Errors.Should().Contain(erro => erro.Field == "termos[0].regras.obrigatoriedade.predicado[0][0].operador" && erro.Error.Code == "CondicaoDnf.OperadorInvalido");
        resultado.Errors.Should().Contain(erro => erro.Field == "termos[0].regras.obrigatoriedade" && erro.Error.Code == TermoExigidoFormularioErrorCodes.ObrigatoriedadeInvalida);
    }

    [Fact]
    public async Task Handle_TipoDesconhecidoEPredicadoIncompativel_RecusaAmbos()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = CenarioDosTermosDaConvocacao.Cenario();
        TermoExigidoInput termo = TermoPosterior(cenario);
        CondicaoPrecondicaoInput[][] predicado = [[new("MODALIDADE_CONVOCACAO", "MAIOR_IGUAL", JsonSerializer.SerializeToElement("AC"))]];
        termo = termo with { Regras = termo.Regras! with { Obrigatoriedade = new("TALVEZ", predicado) } };
        Result resultado = await GravarNoCenarioAsync(cenario, "INEXISTENTE", [termo]);
        resultado.Errors.Should().Contain(erro => erro.Field == "termos[0].regras.obrigatoriedade" && erro.Error.Code == TermoExigidoFormularioErrorCodes.ObrigatoriedadeInvalida);
        resultado.Errors.Should().Contain(erro => erro.Field == "termos[0].regras.obrigatoriedade.predicado[0][0].operador" && erro.Error.Code == PredicadoDnfErrorCodes.OperadorIncompativelComDominio);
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
            ("termos[0].termo.versaoId", TermoExigidoFormularioErrorCodes.VersaoNaoEncontrada),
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
