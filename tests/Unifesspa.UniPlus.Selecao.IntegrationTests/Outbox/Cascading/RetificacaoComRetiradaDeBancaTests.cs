namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.CenarioDeProcessoComDuasBancas;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.RetificacaoDeProcessoPublicadoDeTeste;


[Collection(CascadingCollection.Name)]
public sealed class RetificacaoComRetiradaDeBancaTests(CascadingFixture fixture)
{
    private readonly CenarioDeProcessoComDuasBancas _cenario = new(fixture);

    [Fact]
    public async Task Retificar_RetiradaDeBancaComDesignacaoDePessoa_RecusaSemGravar()
    {
        (HttpClient cliente, Guid processo, _, _, _, JsonObject vigente, _) = await _cenario.PublicarComDuasBancasAsync(nameof(Retificar_RetiradaDeBancaComDesignacaoDePessoa_RecusaSemGravar));
        Guid banca = ConferirBancasDaFase(vigente, BancaMantida, BancaRetirada)[1];
        await _cenario.DesignarPessoaAsync(processo, banca);
        JsonObject alterada = SemBancaRetirada(vigente);
        await ConferirRecusaSemGravacaoAsync(cliente, processo, alterada, ApoioDaComposicaoConcorrente.CodigoNaRespostaDaBancaComDesignacao);
    }

    [Fact]
    public async Task Retificar_RetiradaDeBancaEmFaseIniciada_Recusa()
    {
        DateTimeOffset agora = DateTimeOffset.UtcNow;
        OpcoesDoProcessoSeletivoPublicavel opcoes = CenarioDeProcessoComDuasBancas.ProcessoComAnteriorConcluivel(
            nameof(Retificar_RetiradaDeBancaEmFaseIniciada_Recusa), agora);
        await using CenarioDaRetificacaoAtomica cenario = await CenarioDaRetificacaoAtomica.PublicadoComOpcoesAsync(fixture, opcoes, agora);
        JsonObject vigente = await AcrescentarFaseAsync(cenario);
        await _cenario.ConcluirFaseAnteriorAsync(cenario);
        await ConferirFaseEmAndamentoAsync(cenario.Cliente, cenario.ProcessoId);
        FakeTimeProvider relogio = cenario.Relogio ?? throw new InvalidOperationException("O cenário exige um relógio controlado.");
        await ConferirRecusaSemGravacaoAsync(cenario.Cliente, cenario.ProcessoId, SemBancaRetirada(vigente),
            "uniplus.selecao.retificacao.fase_em_andamento_alterada", DateOnly.FromDateTime(relogio.GetUtcNow().UtcDateTime));
    }

    private async Task<JsonObject> AcrescentarFaseAsync(CenarioDaRetificacaoAtomica cenario)
    {
        await _cenario.SemearCatalogosAsync();
        (JsonObject configuracao, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cenario.Cliente, cenario.ProcessoId);
        await _cenario.AcrescentarFaseComDuasBancasAsync(configuracao);
        await RetificarAsync(cenario.Cliente, cenario.ProcessoId, await cenario.SemearDocumentoAsync(), configuracao, "001/2026-R1");
        (JsonObject vigente, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cenario.Cliente, cenario.ProcessoId);
        return vigente;
    }

    private static async Task ConferirFaseEmAndamentoAsync(HttpClient cliente, Guid processo)
    {
        JsonObject andamento = await ConsultaDoAndamentoDeTeste.ConsultarAsync(cliente, processo);
        JsonNode fase = andamento["fases"]!.AsArray()
            .Select(item => item ?? throw new InvalidOperationException("A fase não pode ser nula."))
            .Single(item => item["chave"]!.GetValue<string>() == Fase);
        fase["andamento"]!["codigo"]!.GetValue<string>().Should().Be("EM_ANDAMENTO");
    }

    [Fact]
    public async Task Retificar_BancaNovaComChaveDeBancaRetirada_Recusa()
    {
        (HttpClient cliente, Guid processo, _, _, _, JsonObject vigente, _) = await _cenario.PublicarComDuasBancasAsync(nameof(Retificar_BancaNovaComChaveDeBancaRetirada_Recusa));
        await _cenario.RetirarBancaAsync(cliente, processo, vigente);
        (JsonObject atual, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        atual["versao"]!.GetValue<int>().Should().Be(3);
        JsonObject alterada = atual.DeepClone().AsObject();
        BancasDaFase(alterada).Add(NovaBanca(BancaRetirada));
        await ConferirRecusaSemGravacaoAsync(cliente, processo, alterada, "uniplus.selecao.documento_da_configuracao.chave_repetida");
    }

    private async Task ConferirRecusaSemGravacaoAsync(HttpClient cliente, Guid processo, JsonObject alterada, string codigo, DateOnly? dataDoAto = null)
    {
        (JsonObject vigente, string hash) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        List<VersaoConfiguracao> versoes = await VersoesEmOrdemAsync(fixture, processo);
        List<IdentidadeDaBanca> bancas = await LerBancasAsync(processo);
        int atos = await EstadoDaRetificacaoNoBanco.AtosDoProcessoAsync(fixture.Factory.Services, processo);
        Guid documento = await PublicacaoPeloEndpointDeTeste.SemearDocumentoConfirmadoAsync(fixture.Factory, processo);
        using HttpResponseMessage resposta = await EnviarComAConfiguracaoAsync(cliente, processo, documento, alterada, dataDoAto);
        await ApoioDaComposicaoConcorrente.ConferirRecusaAsync(resposta, codigo);
        await ConferirEstadoAposRecusaAsync(cliente, processo, vigente, hash, versoes, bancas, atos);
    }

    private async Task ConferirEstadoAposRecusaAsync(HttpClient cliente, Guid processo, JsonObject vigente, string hash,
        List<VersaoConfiguracao> versoes, List<IdentidadeDaBanca> bancas, int atos)
    {
        (JsonObject atual, string hashAtual) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        JsonNode.DeepEquals(atual, vigente).Should().BeTrue();
        hashAtual.Should().Be(hash);
        (await VersoesEmOrdemAsync(fixture, processo)).Select(versao => (versao.Id, versao.HashConfiguracao))
            .Should().Equal(versoes.Select(versao => (versao.Id, versao.HashConfiguracao)));
        (await LerBancasAsync(processo)).Select(banca => (banca.Id, banca.Chave.Valor, banca.RetiradaNaVersao))
            .Should().BeEquivalentTo(bancas.Select(banca => (banca.Id, banca.Chave.Valor, banca.RetiradaNaVersao)));
        (await EstadoDaRetificacaoNoBanco.AtosDoProcessoAsync(fixture.Factory.Services, processo)).Should().Be(atos);
    }

    [Fact]
    public async Task Retificar_RetiradaDeUmaDasBancasDaFaseNaoIniciada_GravaNovaVersaoMarcandoARetirada()
    {
        (HttpClient cliente, Guid processo, _, _, _, JsonObject versaoDois, string hash) =
            await _cenario.PublicarComDuasBancasAsync(nameof(Retificar_RetiradaDeUmaDasBancasDaFaseNaoIniciada_GravaNovaVersaoMarcandoARetirada));
        Guid[] bancas = ConferirBancasDaFase(versaoDois, BancaMantida, BancaRetirada);
        List<IdentidadeDaBanca> antes = await LerBancasAsync(processo, bancas);
        string hashNoBanco = (await VersoesEmOrdemAsync(fixture, processo))[1].HashConfiguracao;
        await _cenario.RetirarBancaAsync(cliente, processo, versaoDois);
        await ConferirRetiradaAsync(cliente, processo, versaoDois, hash, hashNoBanco, bancas, antes);
    }

    private async Task ConferirRetiradaAsync(HttpClient cliente, Guid processo, JsonObject versaoDois, string hash, string hashNoBanco, Guid[] bancas, List<IdentidadeDaBanca> antes)
    {
        (JsonObject atual, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        atual["versao"]!.GetValue<int>().Should().Be(3);
        ConferirBancasDaFase(atual, BancaMantida).Should().Equal(bancas[0]);
        (JsonObject antiga, string hashAntigo) = await ExportarVersaoDoisAsync(cliente, processo);
        JsonNode.DeepEquals(antiga, versaoDois).Should().BeTrue();
        hashAntigo.Should().Be(hash);
        ConferirBancasDaFase(antiga, BancaMantida, BancaRetirada).Should().Equal(bancas);
        List<VersaoConfiguracao> versoes = await VersoesEmOrdemAsync(fixture, processo);
        versoes.Should().HaveCount(3);
        versoes[1].HashConfiguracao.Should().Be(hashNoBanco);
        ConferirBancasNoBanco(antes, await LerBancasAsync(processo, bancas));
    }

    private async Task<List<IdentidadeDaBanca>> LerBancasAsync(Guid processo, Guid[]? bancas = null)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext contexto = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        return await contexto.Set<IdentidadeDaBanca>().AsNoTracking()
            .Where(banca => banca.ProcessoSeletivoId == processo && (bancas == null || bancas.Contains(banca.Id))).ToListAsync();
    }

    private static void ConferirBancasNoBanco(List<IdentidadeDaBanca> antes, List<IdentidadeDaBanca> depois)
    {
        antes.Should().HaveCount(2);
        antes.Should().OnlyContain(banca => banca.RetiradaNaVersao == null);
        depois.Should().HaveCount(antes.Count);
        depois.Select(banca => banca.Id).Should().BeEquivalentTo(antes.Select(banca => banca.Id));
        depois.Single(banca => banca.Chave.Valor == BancaMantida).RetiradaNaVersao.Should().BeNull();
        depois.Single(banca => banca.Chave.Valor == BancaRetirada).RetiradaNaVersao.Should().Be(3);
    }
}
