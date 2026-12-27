namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Publicacoes.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ConferenciaDoTipoDeReferenciaDaAnaliseTests
{
    private static readonly DateOnly Dia = new(2026, 12, 28);
    private readonly ITipoAtoPublicadoReader _catalogo = Substitute.For<ITipoAtoPublicadoReader>();

    [Fact]
    public async Task Conferir_ReferenciaAusente_NaoConsultaOCatalogo()
    {
        IReadOnlyList<FieldError> recusas = await ConferirAsync(null, "EDITAL");
        recusas.Should().BeEmpty();
        await _catalogo.DidNotReceiveWithAnyArgs().ObterVigenteAsync(default!, default, default);
    }

    [Theory]
    [InlineData("INEXISTENTE")]
    [InlineData("SEM_VIGENCIA")]
    public async Task Conferir_SemVersaoVigente_Recusa(string codigo)
    {
        IReadOnlyList<FieldError> recusas = await ConferirAsync(codigo, "EDITAL");
        recusas.Should().ContainSingle().Which.Error.Code.Should().Be(ProcessoSeletivoErrorCodes.TipoDeAtoSemVersaoVigente);
    }

    [Fact]
    public async Task Conferir_CongelanteIgualAoDaAbertura_Aceita()
    {
        PrepararTipo("EDITAL", congela: true);
        (await ConferirAsync("EDITAL", "EDITAL")).Should().BeEmpty();
    }

    [Fact]
    public async Task Conferir_CongelanteDiferenteDoDaAbertura_Recusa()
    {
        PrepararTipo("OUTRO", congela: true);
        IReadOnlyList<FieldError> recusas = await ConferirAsync("OUTRO", "EDITAL");
        recusas.Should().ContainSingle().Which.Error.Code.Should().Be(ProcessoSeletivoErrorCodes.TipoDeReferenciaCongelanteDiferente);
    }

    [Fact]
    public async Task Conferir_ConvocacaoVigenteQueNaoCongela_Aceita()
    {
        PrepararTipo("CONVOCACAO", congela: false);
        (await ConferirAsync("CONVOCACAO", "EDITAL")).Should().BeEmpty();
    }

    [Fact]
    public async Task Retificar_SemMudarReferencia_NaoConsultaOTipoDaReferencia()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado();
        DeclararReferencia(cenario, "REFERENCIA_ANTERIOR");

        (Result resposta, _) = await cenario.RetificarAsync();

        resposta.IsSuccess.Should().BeTrue();
        await cenario.Servicos.TiposDeAto.DidNotReceive().ObterVigenteAsync("REFERENCIA_ANTERIOR", Arg.Any<DateOnly>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Conferir_ReferenciaSemVersaoEDocumentoAusente_SomaAsRecusas()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado();
        DeclararReferencia(cenario, "REFERENCIA_INEXISTENTE");
        cenario.Servicos.ComDocumentos(Substitute.For<IDocumentoAPublicarRepository>());
        EditalDeclarado edital = new("001/2026", null, null, Guid.NewGuid(), null);

        Result<AtoEDocumentoConferidos> resultado = await cenario.Servicos.AtoEDocumento().ConferirAsync(
            cenario.Processo.Id, edital, PublicacaoDeTeste.NovoAto(), new PrimeiraPublicacao(), CancellationToken.None, cenario.Processo);

        resultado.Errors.Select(erro => erro.Error.Code).Should().Equal(
            ConferenciaDoDocumentoDoEdital.NaoEncontrado, ProcessoSeletivoErrorCodes.TipoDeAtoSemVersaoVigente);
    }

    [Fact]
    public async Task Retificar_TipoIgualAoRetificadorMasDiferenteDaAbertura_Recusa()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado();
        VersaoConfiguracao versao = (await cenario.Servicos.Repositorio.ObterVersaoAtualAsync(cenario.Processo.Id))!;
        PrepararAbertura(cenario, versao);
        RetificacaoPeloDocumento origem = RetificacaoComReferencia(versao);
        EditalDeclarado edital = new("001/2026", null, null, Guid.NewGuid(), null);

        Result<AtoEDocumentoConferidos> resultado = await cenario.Servicos.AtoEDocumento().ConferirAsync(
            cenario.Processo.Id, edital, PublicacaoDeTeste.NovoAto() with { TipoAtoCodigo = "RETIFICADOR" }, origem, CancellationToken.None, cenario.Processo);

        resultado.Errors.Select(erro => erro.Error.Code).Should().Equal(
            ConferenciaDoDocumentoDoEdital.NaoEncontrado, ProcessoSeletivoErrorCodes.TipoDeReferenciaCongelanteDiferente);
    }

    [Fact]
    public async Task Retificar_RetiraAReferencia_NaoConsultaOTipoDaAbertura()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado();
        VersaoConfiguracao versao = (await cenario.Servicos.Repositorio.ObterVersaoAtualAsync(cenario.Processo.Id))!;
        cenario.Servicos.ComDocumentos(Substitute.For<IDocumentoAPublicarRepository>());
        EditalDeclarado edital = new("001/2026", null, null, Guid.NewGuid(), null);

        await cenario.Servicos.AtoEDocumento().ConferirAsync(cenario.Processo.Id, edital, PublicacaoDeTeste.NovoAto(),
            RetificacaoComReferencia(versao, null), CancellationToken.None, cenario.Processo);

        await cenario.Servicos.Repositorio.DidNotReceiveWithAnyArgs().ObterVersaoPorNumeroAsync(default, default, default);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Retificar_ReferenciaNaoCongelanteOuSemVigencia_NaoConsultaAbertura(bool vigente)
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado();
        VersaoConfiguracao versao = (await cenario.Servicos.Repositorio.ObterVersaoAtualAsync(cenario.Processo.Id))!;
        if (vigente) cenario.Servicos.TiposDeAto.ObterVigenteAsync("RETIFICADOR", Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns(new TipoAtoPublicadoView("RETIFICADOR", "Resultado", false, false, false, false));
        EditalDeclarado edital = new("001/2026", null, null, Guid.NewGuid(), null);
        await cenario.Servicos.AtoEDocumento().ConferirAsync(cenario.Processo.Id, edital, PublicacaoDeTeste.NovoAto(),
            RetificacaoComReferencia(versao), CancellationToken.None, cenario.Processo);
        await cenario.Servicos.Repositorio.DidNotReceiveWithAnyArgs().ObterVersaoPorNumeroAsync(default, default, default);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Retificar_ReferenciaCongelanteSemAbertura_LancaExcecaoClara(bool temVersao)
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado();
        VersaoConfiguracao versao = (await cenario.Servicos.Repositorio.ObterVersaoAtualAsync(cenario.Processo.Id))!;
        PrepararAbertura(cenario, versao);
        cenario.Servicos.Repositorio.ObterVersaoPorNumeroAsync(cenario.Processo.Id, 1, Arg.Any<CancellationToken>()).Returns(temVersao ? versao : null);
        cenario.Servicos.Atos.ListarTiposDosAtosAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([]);
        EditalDeclarado edital = new("001/2026", null, null, Guid.NewGuid(), null);
        Func<Task> conferir = async () => await cenario.Servicos.AtoEDocumento().ConferirAsync(cenario.Processo.Id, edital,
            PublicacaoDeTeste.NovoAto(), RetificacaoComReferencia(versao), CancellationToken.None, cenario.Processo);
        (await conferir.Should().ThrowAsync<InvalidOperationException>()).Which.Message.Should().Contain(temVersao ? "ato de abertura" : "primeira versão");
    }

    [Fact]
    public async Task Retificar_ReferenciaSemVigenciaEProtecaoPendente_AcumulaNaOrdem()
    {
        CenarioDasExigenciasNaRetificacao cenario = CenarioDasExigenciasNaRetificacao.Criar();
        ITipoDocumentoReader tipos = Substitute.For<ITipoDocumentoReader>();
        TipoDocumentoView tipo = CadastrosVivos.TipoDocumento("LAUDO_MEDICO");
        tipos.ListarVivosAsync(Arg.Any<CancellationToken>()).Returns([tipo with { Protecao = tipo.Protecao with { Aprovada = false } }]);
        cenario.Servicos.ComTiposDocumento(tipos);
        JsonObject documento = (JsonObject)cenario.Documento.DeepClone();
        documento["identificacao"]!["tipoDeAtoDeReferenciaDaAnalise"] = "REFERENCIA_INEXISTENTE";
        Result resposta = await cenario.RetificarAsync(documento);
        resposta.Errors.Select(static erro => erro.Error.Code).Should().Equal(
            ProcessoSeletivoErrorCodes.TipoDeAtoSemVersaoVigente, "ProcessoSeletivo.TipoDocumentoComProtecaoPendente");
    }

    private static void DeclararReferencia(CenarioDeRetificacaoPublicada cenario, string referencia)
    {
        PlanoDaRetificacao plano = PlanoDaRetificacao.DosPeriodos(new([], [])) with
        {
            MudaOTipoDeAtoDeReferenciaDaAnalise = true,
            TipoDeAtoDeReferenciaDaAnalise = referencia,
        };
        cenario.Processo.AplicarDocumentoDaRetificacao(plano).IsSuccess.Should().BeTrue();
    }

    private static void PrepararAbertura(CenarioDeRetificacaoPublicada cenario, VersaoConfiguracao versao)
    {
        cenario.Servicos.Repositorio.ObterVersaoPorNumeroAsync(cenario.Processo.Id, 1, Arg.Any<CancellationToken>()).Returns(versao);
        cenario.Servicos.Atos.ListarTiposDosAtosAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(["ABERTURA"]);
        cenario.Servicos.TiposDeAto.ObterVigenteAsync("RETIFICADOR", Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns(new TipoAtoPublicadoView("RETIFICADOR", "Retificador", true, false, false, false));
        cenario.Servicos.ComDocumentos(Substitute.For<IDocumentoAPublicarRepository>());
    }

    private static RetificacaoPeloDocumento RetificacaoComReferencia(VersaoConfiguracao versao, string? referencia = "RETIFICADOR")
    {
        IdentificacaoNoDocumento identificacao = new(null, null, null, null, null, null, null) { TipoDeAtoDeReferenciaDaAnalise = referencia };
        AlteracoesDoDocumento alteracoes = new([new("/identificacao", null, "tipoDeAtoDeReferenciaDaAnalise",
            "/identificacao/tipoDeAtoDeReferenciaDaAnalise", TipoDaAlteracao.CampoAlterado)]);
        DocumentoDaRetificacao documento = new(alteracoes, new([], []), new(identificacao, []), new JsonObject());
        return new(new(versao, PrecondicaoIfMatch.Curinga, "Correção", null!), documento);
    }

    private Task<IReadOnlyList<FieldError>> ConferirAsync(string? referencia, string abertura) =>
        new ConferenciaDoTipoDeAto(_catalogo).RecusasDaReferenciaAsync(referencia, abertura, Dia, "identificacao.tipoDeAtoDeReferenciaDaAnalise", CancellationToken.None);

    private void PrepararTipo(string codigo, bool congela) =>
        _catalogo.ObterVigenteAsync(codigo, Dia, Arg.Any<CancellationToken>())
            .Returns(new TipoAtoPublicadoView(codigo, codigo, congela, false, false, false));
}
