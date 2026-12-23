namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.InstantesEmMicrossegundos;

[Collection(ColecaoInstantesEmResiduo.Name)]
public sealed class ConsumoDaCorrecaoComArquivoEndpointTests(InstantesEmResiduoFixture fixture)
{
    private readonly ApoioDaInscricaoEnviadaNoEndpoint _apoio = new(fixture);

    [Fact]
    public async Task Aplicar_ArquivoVerificadoForaDaListaAceita_MantemArquivoNaCorrecao()
    {
        (Guid processo, Guid exigencia) = await _apoio.PrepararInscricaoEnviadaAsync();
        Guid novo = await _apoio.IniciarEConfirmarCorrecaoAsync(processo, exigencia);
        await _apoio.VerificarArquivoAsync(novo);
        await AplicarSemArquivoAceitoAsync(processo);
        ConferirArquivoNaoIntegrado(processo, novo);
    }

    private async Task AplicarSemArquivoAceitoAsync(Guid processo)
    {
        using IServiceScope escopo = fixture.Factory.Services.CreateScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Guid inscricao = db.Inscricoes.Single(i => i.ProcessoSeletivoId == processo).Id;
        ICorrecaoPendenteRepository repositorio = escopo.ServiceProvider.GetRequiredService<ICorrecaoPendenteRepository>();
        CorrecoesDaInscricao correcoes = await repositorio.ObterDaInscricaoAsync(inscricao, CancellationToken.None);
        ConfiguracaoAvaliavel configuracao = await ConfiguracaoDaInscricaoAsync(escopo.ServiceProvider, db, inscricao);
        await escopo.ServiceProvider.GetRequiredService<IAplicacaoDaCorrecaoNoEnvio>()
            .AplicarAsync(inscricao, correcoes, new HashSet<Guid>(), configuracao, fixture.Factory.Relogio.GetUtcNow(), CancellationToken.None);
        await db.SaveChangesAsync();
    }

    private static async Task<ConfiguracaoAvaliavel> ConfiguracaoDaInscricaoAsync(IServiceProvider servicos, UniPlusDbContext db, Guid inscricaoId)
    {
        InscricaoRecord inscricao = db.Inscricoes.AsNoTracking().Single(i => i.Id == inscricaoId);
        Result<ContextoDaVersaoFixada> versao = await servicos.GetRequiredService<ContextoDaVersaoFixadaResolver>().ResolverAsync(
            inscricao.VersaoFormularioId, inscricao.ProcessoSeletivoId, inscricao.OfertaCursoId, inscricao.OfertaCursoSegundaOpcaoId, CancellationToken.None);
        return versao.Value!.Configuracao;
    }

    private void ConferirArquivoNaoIntegrado(Guid processo, Guid novo)
    {
        using IServiceScope escopo = fixture.Factory.Services.CreateScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Guid inscricao = db.Inscricoes.Single(i => i.ProcessoSeletivoId == processo).Id;
        Guid correcao = db.CorrecoesPendentes.Single(c => c.InscricaoId == inscricao).Id;
        Guid apresentacao = db.ApresentacoesDaCorrecaoPendente.Single(a => a.CorrecaoPendenteId == correcao).Id;
        ArquivoDaApresentacao arquivo = db.ArquivosDaApresentacao.AsNoTracking().Single(a => a.Id == novo);
        arquivo.ApresentacaoDaCorrecaoPendenteId.Should().Be(apresentacao);
        arquivo.ApresentacaoId.Should().BeNull();
        arquivo.Situacao.Should().Be(SituacaoDoArquivoDoCandidato.Verificado);
        db.ArquivosAApagar.Any(a => a.ObjectKey == arquivo.ObjectKey || a.ObjectKey == arquivo.ChaveDefinitivaPrevista).Should().BeFalse();
    }

    [Fact]
    public async Task Enviar_ArquivoVerificadoERetirada_ConsomeCorrecaoEPreservaArquivos()
    {
        (Guid processo, Guid exigencia) = await _apoio.PrepararInscricaoEnviadaAsync();
        Guid original = _apoio.ArquivoEnviado(processo);
        Guid novo = await _apoio.IniciarEConfirmarCorrecaoAsync(processo, exigencia);
        await _apoio.VerificarArquivoAsync(novo);
        using HttpResponseMessage retirada = await _apoio.RetirarAsync(processo, original);
        retirada.StatusCode.Should().Be(HttpStatusCode.NoContent);
        using HttpResponseMessage envio = await EnviarAsync(processo);
        envio.StatusCode.Should().Be(HttpStatusCode.OK, await envio.Content.ReadAsStringAsync());
        ConferirArquivosAposEnvio(processo, original, novo);
    }

    [Fact]
    public async Task Enviar_ArquivoEmVerificacao_MantemCorrecaoESemLimpeza()
    {
        (Guid processo, Guid exigencia) = await _apoio.PrepararInscricaoEnviadaAsync();
        Guid novo = await _apoio.IniciarEConfirmarCorrecaoAsync(processo, exigencia);
        using HttpResponseMessage envio = await EnviarAsync(processo);
        envio.StatusCode.Should().Be(HttpStatusCode.OK, await envio.Content.ReadAsStringAsync());
        ConferirArquivoEmVerificacao(processo, novo);
    }

    private void ConferirArquivoEmVerificacao(Guid processo, Guid novo)
    {
        using IServiceScope escopo = fixture.Factory.Services.CreateScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Guid inscricao = db.Inscricoes.Single(i => i.ProcessoSeletivoId == processo).Id;
        Guid correcao = db.CorrecoesPendentes.Single(c => c.InscricaoId == inscricao).Id;
        Guid apresentacao = db.ApresentacoesDaCorrecaoPendente.Single(a => a.CorrecaoPendenteId == correcao).Id;
        ArquivoDaApresentacao arquivo = db.ArquivosDaApresentacao.AsNoTracking().Single(a => a.Id == novo);
        arquivo.ApresentacaoDaCorrecaoPendenteId.Should().Be(apresentacao);
        arquivo.ApresentacaoId.Should().BeNull();
        arquivo.Situacao.Should().Be(SituacaoDoArquivoDoCandidato.EmVerificacao);
        db.ArquivosAApagar.Any(a => a.ObjectKey == arquivo.ObjectKey || a.ObjectKey == arquivo.ChaveDefinitivaPrevista).Should().BeFalse();
    }

    private void ConferirArquivosAposEnvio(Guid processo, Guid original, Guid novo)
    {
        using IServiceScope escopo = fixture.Factory.Services.CreateScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Guid inscricao = db.Inscricoes.Single(i => i.ProcessoSeletivoId == processo).Id;
        db.CorrecoesPendentes.Any(c => c.InscricaoId == inscricao).Should().BeFalse();
        ArquivoDaApresentacao integrado = db.ArquivosDaApresentacao.AsNoTracking().Single(a => a.Id == novo);
        integrado.ApresentacaoId.Should().NotBeNull();
        integrado.ApresentacaoDaCorrecaoPendenteId.Should().BeNull();
        db.ApresentacoesDeDocumento.Any(a => a.Id == integrado.ApresentacaoId).Should().BeTrue();
        db.ArquivosDaApresentacao.AsNoTracking().Any(a => a.Id == original).Should().BeFalse("o arquivo ainda não apresentado que a pessoa retirou sai do banco");
    }

    private async Task<HttpResponseMessage> EnviarAsync(Guid processo)
    {
        using HttpResponseMessage leitura = await _apoio.Processo.EnviarComoCandidatoAsync(HttpMethod.Get, processo, null, true);
        using JsonDocument json = JsonDocument.Parse(await leitura.Content.ReadAsStringAsync());
        object pedido = InscricaoPelaBordaDeTeste.PedidoDeEnvio(json.RootElement);
        await using WebApplicationFactory<HostAssemblyMarker> host = _apoio.HostComGeoQueConfirma();
        return await _apoio.Processo.EnviarComoCandidatoAsync(HttpMethod.Post, processo, pedido, true, leitura.Headers.ETag!.Tag, "/envio", host);
    }
}
