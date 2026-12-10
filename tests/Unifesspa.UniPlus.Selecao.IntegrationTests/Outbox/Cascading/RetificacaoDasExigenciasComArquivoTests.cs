namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.InstantesEmMicrossegundos;

[Collection(ColecaoInstantesEmResiduo.Name)]
public sealed class RetificacaoDasExigenciasComArquivoTests(InstantesEmResiduoFixture fixture)
{
    [Fact]
    public async Task Retificar_RetirarExigenciaComArquivo_DeixaDeContarEPermaneceGuardado()
    {
        CenarioDaRetificacaoDeExigencias cenario = new(fixture);
        await cenario.PrepararAsync();
        (await cenario.ArquivosGuardadosAsync()).Should().Be(1);
        (await cenario.AvaliarAsync(await cenario.ExigenciasDaVersaoAsync())).SituacoesPorExigencia[cenario.ExigenciaId].Should().Be(StatusResolucaoExigencia.Cumprida);
        (await cenario.SituacoesDoRascunhoAsync())[cenario.ExigenciaId].Should().Be("SATISFEITA");
        JsonObject documento = await cenario.DocumentoAsync();
        cenario.Retirar(documento);
        await cenario.RetificarComSucessoAsync(documento);
        (await cenario.ArquivosGuardadosAsync()).Should().Be(1);
        (await cenario.AvaliarAsync(await cenario.ExigenciasDaVersaoAsync())).SituacoesPorExigencia.Should().NotContainKey(cenario.ExigenciaId);
        (await cenario.SituacoesDoRascunhoAsync()).Should().NotContainKey(cenario.ExigenciaId);
    }

    [Fact]
    public async Task Retificar_ReincluirMesmaChave_RestauraIdentidadeEArquivoConta()
    {
        CenarioDaRetificacaoDeExigencias cenario = new(fixture);
        await cenario.PrepararAsync();
        await RetirarAsync(cenario);
        JsonObject documento = await cenario.DocumentoAsync();
        cenario.Incluir(documento, cenario.Chave);
        await cenario.RetificarComSucessoAsync(documento);
        ExigenciasDeclaradas exigencias = await cenario.ExigenciasDaVersaoAsync();
        exigencias.DocumentosExigidos.Single(e => e.Chave.Valor == cenario.Chave).Id.Should().Be(cenario.ExigenciaId);
        (await cenario.AvaliarAsync(exigencias)).SituacoesPorExigencia[cenario.ExigenciaId].Should().Be(StatusResolucaoExigencia.Cumprida);
        (await cenario.SituacoesDoRascunhoAsync())[cenario.ExigenciaId].Should().Be("SATISFEITA");
        (await cenario.ArquivosGuardadosAsync()).Should().Be(1);
    }

    [Fact]
    public async Task Retificar_MesmoTipoComOutraChave_NaoContaArquivoAnterior()
    {
        CenarioDaRetificacaoDeExigencias cenario = new(fixture);
        await cenario.PrepararAsync();
        Guid tipoOriginal = (await cenario.ExigenciasDaVersaoAsync()).DocumentosExigidos.Single(e => e.Id == cenario.ExigenciaId).TipoDocumentoOrigemId;
        await RetirarAsync(cenario);
        JsonObject documento = await cenario.DocumentoAsync();
        cenario.Incluir(documento, "outra_exigencia");
        await cenario.RetificarComSucessoAsync(documento);
        ExigenciasDeclaradas exigencias = await cenario.ExigenciasDaVersaoAsync();
        await ConferirNovaExigenciaAsync(cenario, exigencias, tipoOriginal);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task Retificar_ExigenciaInvalida_RecusaSemGravar(bool tipoInexistente, bool obrigatoriedadeAlterada)
    {
        CenarioDaRetificacaoDeExigencias cenario = new(fixture);
        await cenario.PrepararAsync();
        JsonObject documento = await cenario.DocumentoAsync();
        int posicaoMantida = CenarioDaRetificacaoDeExigencias.Exigencias(documento).IndexOf(CenarioDaRetificacaoDeExigencias.Exigencias(documento).Single(e => e!["chave"]!.GetValue<string>() == cenario.Chave));
        int posicaoNova = CenarioDaRetificacaoDeExigencias.Exigencias(documento).Count;
        InvalidarExigencia(cenario, documento, tipoInexistente, obrigatoriedadeAlterada);
        Guid edital = await cenario.Apoio.DocumentoDaRetificacaoAsync(cenario.ProcessoId);
        await cenario.AguardarPublicacaoAsync();
        ContagensDaRetificacao antes = await cenario.ContagensAsync();
        EstadoDasExigenciasNaRetificacao estado = await EstadoDasExigenciasNaRetificacao.LerAsync(fixture.Factory.Services, cenario.ProcessoId);
        await ConferirRecusaAsync(cenario, documento, edital, tipoInexistente, obrigatoriedadeAlterada, posicaoNova, posicaoMantida);
        await ConferirEstadoPreservadoAsync(cenario, antes, estado);
    }

    [Fact]
    public async Task Retificar_IncluirExigencia_EnvelopeConservaIdentidadeDaMantida()
    {
        CenarioDaRetificacaoDeExigencias cenario = new(fixture);
        await cenario.PrepararAsync();
        JsonObject documento = await cenario.DocumentoAsync();
        cenario.Incluir(documento, "exigencia_nova");
        await cenario.RetificarComSucessoAsync(documento);
        (await cenario.ContagensAsync()).Versoes.Should().Be(2);
        ExigenciasDeclaradas exigencias = await cenario.ExigenciasDaVersaoAsync();
        exigencias.DocumentosExigidos.Single(e => e.Chave.Valor == cenario.Chave).Id.Should().Be(cenario.ExigenciaId);
        exigencias.DocumentosExigidos.Should().Contain(e => e.Chave.Valor == "exigencia_nova" && e.Id != cenario.ExigenciaId);
    }

    private static async Task ConferirNovaExigenciaAsync(CenarioDaRetificacaoDeExigencias cenario, ExigenciasDeclaradas exigencias, Guid tipoOriginal)
    {
        DocumentoExigido nova = exigencias.DocumentosExigidos.Single(e => e.Chave.Valor == "outra_exigencia");
        nova.Id.Should().NotBe(cenario.ExigenciaId);
        nova.TipoDocumentoOrigemId.Should().Be(tipoOriginal);
        nova.TipoDocumentoCodigo.Should().Be(cenario.ExigenciaOriginal["tipoDocumentoCodigo"]!.GetValue<string>());
        (await cenario.AvaliarAsync(exigencias)).SituacoesPorExigencia[nova.Id].Should().Be(StatusResolucaoExigencia.PendenteDeComprovacao);
        (await cenario.SituacoesDoRascunhoAsync())[nova.Id].Should().Be("PENDENTE");
        (await cenario.ArquivosGuardadosAsync()).Should().Be(1);
    }

    private async Task ConferirEstadoPreservadoAsync(CenarioDaRetificacaoDeExigencias cenario, ContagensDaRetificacao antes, EstadoDasExigenciasNaRetificacao estado)
    {
        (await cenario.ContagensAsync()).Should().Be(antes);
        (await EstadoDasExigenciasNaRetificacao.LerAsync(fixture.Factory.Services, cenario.ProcessoId)).Should().Be(estado);
    }

    private static async Task ConferirRecusaAsync(CenarioDaRetificacaoDeExigencias cenario, JsonObject documento, Guid edital,
        bool tipoInexistente, bool obrigatoriedadeAlterada, int posicaoNova, int posicaoMantida)
    {
        using HttpResponseMessage resposta = await cenario.RetificarAsync(documento, edital);
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, await resposta.Content.ReadAsStringAsync());
        JsonArray erros = JsonNode.Parse(await resposta.Content.ReadAsStringAsync())!["errors"]!.AsArray();
        ConferirCausas(erros, tipoInexistente, obrigatoriedadeAlterada, posicaoNova, posicaoMantida);
    }

    private static async Task RetirarAsync(CenarioDaRetificacaoDeExigencias cenario)
    {
        JsonObject documento = await cenario.DocumentoAsync();
        cenario.Retirar(documento);
        await cenario.RetificarComSucessoAsync(documento);
    }

    private static void ConferirCausas(JsonArray erros, bool tipoInexistente, bool obrigatoriedadeAlterada, int posicaoNova, int posicaoMantida)
    {
        (string? Codigo, string? Caminho)[] causas = [.. erros.Select(erro => (erro!["code"]?.GetValue<string>(), erro["field"]?.GetValue<string>()))];
        if (tipoInexistente) causas.Should().Contain(("uniplus.selecao.documento_exigido.tipo_documento_nao_encontrado", $"/documentosExigidos/exigencias/{posicaoNova}/tipoDocumentoCodigo"));
        if (obrigatoriedadeAlterada) causas.Should().Contain(("uniplus.selecao.retificacao.alteracao_ainda_nao_aceita", $"/documentosExigidos/exigencias/{posicaoMantida}/obrigatorio"));
    }

    private static void InvalidarExigencia(CenarioDaRetificacaoDeExigencias cenario, JsonObject documento, bool tipoInexistente, bool obrigatoriedadeAlterada)
    {
        if (tipoInexistente)
        {
            cenario.Incluir(documento, "exigencia_invalida");
            CenarioDaRetificacaoDeExigencias.Exigencias(documento).Last()!["tipoDocumentoCodigo"] = "TIPO_INEXISTENTE";
        }
        if (obrigatoriedadeAlterada) CenarioDaRetificacaoDeExigencias.Exigencias(documento).Single(e => e!["chave"]!.GetValue<string>() == cenario.Chave)!["obrigatorio"] = false;
    }
}
