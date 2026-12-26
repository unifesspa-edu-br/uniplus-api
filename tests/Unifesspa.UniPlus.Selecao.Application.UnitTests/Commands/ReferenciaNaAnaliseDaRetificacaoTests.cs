namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Publicacoes.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

public sealed class ReferenciaNaAnaliseDaRetificacaoTests
{
    private const string Campo = "identificacao.tipoDeAtoDeReferenciaDaAnalise";

    [Fact]
    public async Task Analisar_ReferenciaInexistente_RecusaNoCampo()
    {
        CenarioDasExigenciasNaRetificacao cenario = CenarioDasExigenciasNaRetificacao.Criar();
        AnaliseDaRetificacaoDto resultado = await cenario.AnalisarAsync(ComReferencia(cenario, "INEXISTENTE"));
        resultado.Errors.Should().Contain(erro => erro.Field == Campo && erro.Error.Code == ProcessoSeletivoErrorCodes.TipoDeAtoSemVersaoVigente);
    }

    [Fact]
    public async Task Analisar_ReferenciaComVigenciaEncerrada_RecusaNoCampo()
    {
        CenarioDasExigenciasNaRetificacao cenario = CenarioDasExigenciasNaRetificacao.Criar();
        cenario.Servicos.TiposDeAto.ObterVigenteAsync("ENCERRADO", Arg.Is<DateOnly>(static dia => dia.Year < 2000), Arg.Any<CancellationToken>())
            .Returns(new TipoAtoPublicadoView("ENCERRADO", "ENCERRADO", false, false, false, false));
        AnaliseDaRetificacaoDto resultado = await cenario.AnalisarAsync(ComReferencia(cenario, "ENCERRADO"));
        resultado.Errors.Should().Contain(erro => erro.Field == Campo && erro.Error.Code == ProcessoSeletivoErrorCodes.TipoDeAtoSemVersaoVigente);
    }

    [Fact]
    public async Task Analisar_ReferenciaCongelanteDiferenteDaAbertura_RecusaNoCampo()
    {
        CenarioDasExigenciasNaRetificacao cenario = CenarioDasExigenciasNaRetificacao.Criar();
        VersaoConfiguracao versao = (await cenario.Servicos.Repositorio.ObterVersaoAtualAsync(cenario.Processo.Id))!;
        cenario.Servicos.Repositorio.ObterVersaoPorNumeroAsync(cenario.Processo.Id, 1, Arg.Any<CancellationToken>()).Returns(versao);
        cenario.Servicos.Atos.ListarTiposDosAtosAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(["ABERTURA"]);
        PrepararTipo(cenario, "OUTRO", true);
        AnaliseDaRetificacaoDto resultado = await cenario.AnalisarAsync(ComReferencia(cenario, "OUTRO"));
        resultado.Errors.Should().Contain(erro => erro.Field == Campo && erro.Error.Code == ProcessoSeletivoErrorCodes.TipoDeReferenciaCongelanteDiferente);
    }

    [Fact]
    public async Task Analisar_ReferenciaVigenteSemCongelamento_NaoRecusaReferencia()
    {
        CenarioDasExigenciasNaRetificacao cenario = CenarioDasExigenciasNaRetificacao.Criar();
        PrepararTipo(cenario, "CONVOCACAO", false);
        AnaliseDaRetificacaoDto resultado = await cenario.AnalisarAsync(ComReferencia(cenario, "CONVOCACAO"));
        resultado.Errors.Should().NotContain(erro => erro.Field == Campo);
    }

    [Fact]
    public async Task Analisar_ReferenciaNaoAlterada_NaoConsultaOCatalogo()
    {
        CenarioDasExigenciasNaRetificacao cenario = CenarioDasExigenciasNaRetificacao.Criar();
        cenario.Documento["identificacao"]!["tipoDeAtoDeReferenciaDaAnalise"] = "ANTERIOR";
        AnaliseDaRetificacaoDto resultado = await cenario.AnalisarAsync((JsonObject)cenario.Documento.DeepClone());
        resultado.Errors.Should().NotContain(erro => erro.Field == Campo);
        await cenario.Servicos.TiposDeAto.DidNotReceive().ObterVigenteAsync("ANTERIOR", Arg.Any<DateOnly>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Analisar_TipoDoAtoEReferenciaInexistente_SomaAsRecusas()
    {
        CenarioDasExigenciasNaRetificacao cenario = CenarioDasExigenciasNaRetificacao.Criar();
        AnaliseDaRetificacaoDto resultado = await cenario.AnalisarAsync(ComReferencia(cenario, "INEXISTENTE"), "ATO_INEXISTENTE");
        resultado.Errors.Select(erro => erro.Field).Should().Equal("ato.tipoAtoCodigo", Campo);
    }

    [Fact]
    public async Task Analisar_AplicacaoRecusadaEReferenciaInexistente_SomaAsRecusas()
    {
        CenarioDasExigenciasNaRetificacao cenario = CenarioDasExigenciasNaRetificacao.Criar(chaves: [CenarioDasExigenciasNaRetificacao.ChaveDaPublicada]);
        JsonObject documento = ComReferencia(cenario, "INEXISTENTE");
        CenarioDasExigenciasNaRetificacao.IncluirSemArquivoDeclarado(documento, 1, "nova", "TIPO_INEXISTENTE");
        AnaliseDaRetificacaoDto resultado = await cenario.AnalisarAsync(documento);
        resultado.Errors.Should().HaveCountGreaterThan(1);
        resultado.Errors[0].Field.Should().Be(Campo);
        resultado.Errors.Should().Contain(erro => erro.Error.Code == ProcessoSeletivoErrorCodes.TipoDocumentoDoVinculoNaoEncontrado);
    }

    [Fact]
    public async Task Analisar_ConferenciaRecusadaEReferenciaInexistente_SomaAsRecusas()
    {
        CenarioDasExigenciasNaRetificacao cenario = CenarioDasExigenciasNaRetificacao.Criar();
        cenario.Servicos.ComFusoDaConferencia(new ResolvedorFusoIndisponivelDeTeste());
        Result<AnaliseDaRetificacaoDto> resultado = await cenario.ResultadoDaAnaliseAsync(ComReferencia(cenario, "INEXISTENTE"));
        resultado.IsFailure.Should().BeTrue();
        resultado.Errors.Select(erro => erro.Error.Code).Should().Equal(
            ProcessoSeletivoErrorCodes.TipoDeAtoSemVersaoVigente, "ProcessoSeletivo.FusoInstitucionalNaoReconhecido");
        resultado.Errors[0].Field.Should().Be(Campo);
    }

    private static JsonObject ComReferencia(CenarioDasExigenciasNaRetificacao cenario, string codigo)
    {
        JsonObject documento = (JsonObject)cenario.Documento.DeepClone();
        documento["identificacao"]!["tipoDeAtoDeReferenciaDaAnalise"] = codigo;
        return documento;
    }

    private static void PrepararTipo(CenarioDasExigenciasNaRetificacao cenario, string codigo, bool congela) =>
        cenario.Servicos.TiposDeAto.ObterVigenteAsync(codigo, Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns(new TipoAtoPublicadoView(codigo, codigo, congela, false, false, false));
}
