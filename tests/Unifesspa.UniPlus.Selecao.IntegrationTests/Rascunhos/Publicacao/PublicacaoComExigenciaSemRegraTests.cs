namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos.Publicacao;

using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static CenarioDaPublicacaoDoRascunho;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos.ClienteDoRascunhoDeTeste;

[Collection(CascadingCollection.Name)]
public sealed class PublicacaoComExigenciaSemRegraTests(CascadingFixture fixture) : IAsyncLifetime, IAsyncDisposable
{
    private const string Conta = "conta_ficticia_documentos";
    private readonly CenarioDaPublicacaoDoRascunho _cenario = new(fixture);
    private readonly string _tipoCodigo = $"DOC_{Guid.CreateVersion7():N}"[..20].ToUpperInvariant();

    public async Task InitializeAsync()
    {
        await _cenario.ConcederConfigurarEPublicarAsync(Conta, UnidadesDeTeste.Ceps.OrigemId);
        await SemearTipoAprovadoAsync();
    }
    Task IAsyncLifetime.DisposeAsync() => _cenario.DisposeAsync().AsTask();
    public ValueTask DisposeAsync() => _cenario.DisposeAsync();

    [Fact]
    public async Task DocumentoSemRegra_PublicacaoRecusadaERascunhoPreservado()
    {
        RascunhoPronto rascunho = await _cenario.CriarRascunhoCompletoAsync(Conta, documento => AcrescentarExigencia(documento, false));
        using HttpResponseMessage resposta = await _cenario.PublicarAsync(Conta, rascunho);
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        JsonElement problema = await Corpo(resposta);
        JsonElement[] erros = [.. problema.GetProperty("errors").EnumerateArray()];
        JsonElement causa = erros.Should().ContainSingle(erro => erro.GetProperty("code").GetString() == "uniplus.selecao.processo_seletivo.conformidade_insuficiente").Subject;
        causa.GetProperty("field").GetString().Should().Be("/documentosExigidos/exigencias/0");
        causa.GetProperty("message").GetString().Should().Contain($"{_tipoCodigo} — Comprovante fictício não é citado por nenhuma regra de documento");
        (await _cenario.ContarAsync(rascunho.Id)).Should().Be(new ContagemDaPublicacao(0, 0, 0, 0, 1));
    }

    [Fact]
    public async Task DocumentoCitado_PublicaEPermiteLerProcesso()
    {
        RascunhoPronto rascunho = await _cenario.CriarRascunhoCompletoAsync(Conta, documento => AcrescentarExigencia(documento, true));
        using HttpResponseMessage publicacao = await _cenario.PublicarAsync(Conta, rascunho);
        publicacao.StatusCode.Should().Be(HttpStatusCode.Created, await publicacao.Content.ReadAsStringAsync());
        using HttpResponseMessage leitura = await _cenario.Cliente.EnviarAsync(Conta, HttpMethod.Get, $"/api/selecao/processos-seletivos/{rascunho.Id}");
        leitura.StatusCode.Should().Be(HttpStatusCode.OK, await leitura.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task DocumentoOpcionalCitado_PublicaELeConsequencia()
    {
        RascunhoPronto rascunho = await _cenario.CriarRascunhoCompletoAsync(Conta, documento => AcrescentarOpcional(documento, true, false));
        await PublicaELeConsequenciaAsync(_cenario, rascunho);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DocumentoOpcionalNoFormularioDoRecurso_ExigeRegra(bool comRegra)
    {
        await using CenarioDaPublicacaoDoRascunho cenario = new(fixture, comCicloDeRecurso: true);
        await cenario.ConcederConfigurarEPublicarAsync(Conta, UnidadesDeTeste.Ceps.OrigemId);
        RascunhoPronto rascunho = await cenario.CriarRascunhoCompletoAsync(Conta, documento => AcrescentarOpcional(documento, comRegra, true));
        if (comRegra) { await PublicaELeConsequenciaAsync(cenario, rascunho); }
        else { await RecusaDocumentoAsync(cenario, rascunho); }
    }

    private static async Task PublicaELeConsequenciaAsync(CenarioDaPublicacaoDoRascunho cenario, RascunhoPronto rascunho)
    {
        using HttpResponseMessage publicacao = await cenario.PublicarAsync(Conta, rascunho);
        publicacao.StatusCode.Should().Be(HttpStatusCode.Created, await publicacao.Content.ReadAsStringAsync());
        using HttpResponseMessage leitura = await cenario.Cliente.EnviarAsync(Conta, HttpMethod.Get, $"/api/selecao/processos-seletivos/{rascunho.Id}");
        leitura.StatusCode.Should().Be(HttpStatusCode.OK, await leitura.Content.ReadAsStringAsync());
        JsonElement documento = (await Corpo(leitura)).GetProperty("documentosExigidos").EnumerateArray()
            .Single(item => item.GetProperty("chave").GetString() == "comprovante");
        documento.GetProperty("indeferimento").GetProperty("consequenciaDoDescumprimento").GetProperty("codigo")
            .GetString().Should().Be("SEM_EFEITO_NO_RESULTADO");
    }

    private async Task RecusaDocumentoAsync(CenarioDaPublicacaoDoRascunho cenario, RascunhoPronto rascunho)
    {
        using HttpResponseMessage resposta = await cenario.PublicarAsync(Conta, rascunho);
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        JsonElement[] erros = [.. (await Corpo(resposta)).GetProperty("errors").EnumerateArray()];
        erros.Should().Contain(erro => erro.GetProperty("code").GetString() == "uniplus.selecao.processo_seletivo.conformidade_insuficiente"
            && erro.GetProperty("field").GetString() == "/documentosExigidos/exigencias/0"
            && erro.GetProperty("message").GetString()!.Contains($"{_tipoCodigo} — Comprovante fictício não é citado por nenhuma regra de documento", StringComparison.Ordinal));
        (await cenario.ContarAsync(rascunho.Id)).Should().Be(new ContagemDaPublicacao(0, 0, 0, 0, 1));
    }

    private void AcrescentarOpcional(JsonObject documento, bool comRegra, bool recurso)
    {
        AcrescentarExigencia(documento, comRegra);
        JsonNode exigencia = documento["documentosExigidos"]!["exigencias"]!.AsArray().Last()!;
        exigencia["obrigatorio"] = false;
        exigencia["consequenciaDoDescumprimento"] = "SEM_EFEITO_NO_RESULTADO";
        if (!recurso) { return; }
        JsonNode formulario = documento["formularios"]!.AsArray().Single(f => f!["codigo"]!.GetValue<string>() == "RECURSO_RESULTADO")!;
        JsonNode fase = documento["cronograma"]!["fases"]![0]!;
        formulario["faseChave"] = fase["chave"]!.DeepClone();
        fase["regraRecurso"]!["formularioCodigo"] = formulario["codigo"]!.DeepClone();
        exigencia["faseChave"] = formulario["faseChave"]!.DeepClone();
        exigencia["formularioCodigo"] = formulario["codigo"]!.DeepClone();
    }

    private async Task SemearTipoAprovadoAsync()
    {
        TipoDocumento tipo = TipoDocumento.Criar(new DeclaracaoDoTipoDocumento(_tipoCodigo, "Comprovante fictício", null, "IDENTIFICACAO", null, null, null,
            ClassificacaoDeProtecao.Pessoal, "Comprovação documental.", HipoteseLegalTratamento.CumprimentoObrigacaoLegal)).Value!;
        DateTimeOffset instante = new(2026, 11, 2, 9, 0, 0, TimeSpan.Zero);
        tipo.SolicitarAprovacaoDaProtecao("pessoa_ficticia_solicitante", instante).IsSuccess.Should().BeTrue();
        tipo.AprovarProtecao("pessoa_ficticia_aprovadora", instante.AddDays(1)).IsSuccess.Should().BeTrue();
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        banco.Add(tipo);
        await banco.SaveChangesAsync();
    }

    private void AcrescentarExigencia(JsonObject documento, bool comRegra)
    {
        JsonObject bloco = documento["documentosExigidos"]!.AsObject();
        bloco["exigencias"]!.AsArray().Add(ExigenciaNoPrimeiroFormulario(documento));
        if (comRegra)
        {
            bloco["regrasDeComprovacao"]!.AsArray().Add(new JsonObject { ["forma"] = "DOCUMENTO", ["exigenciaChave"] = "comprovante" });
        }
    }

    private JsonObject ExigenciaNoPrimeiroFormulario(JsonObject documento)
    {
        JsonNode formulario = documento["formularios"]!.AsArray().First()!;
        JsonObject exigencia = JsonNode.Parse($"{{{EscolhasDaExigenciaDeTeste.RequisitosJson}}}")!.AsObject();
        exigencia["basesLegais"] = new JsonArray(new JsonObject { ["referencia"] = "Edital", ["abrangencia"] = "INTERNA_EDITAL", ["situacao"] = "RESOLVIDO" });
        exigencia["chave"] = "comprovante";
        exigencia["tipoDocumentoCodigo"] = _tipoCodigo;
        exigencia["faseChave"] = formulario["faseChave"]!.DeepClone();
        exigencia["formularioCodigo"] = formulario["codigo"]!.DeepClone();
        exigencia["aplicabilidade"] = "GERAL";
        exigencia["formatosPermitidos"] = new JsonObject { ["qualquer"] = true };
        exigencia["obrigatorio"] = true;
        return exigencia;
    }
}
