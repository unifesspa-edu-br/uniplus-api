namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.InstantesEmMicrossegundos;

using static Unifesspa.UniPlus.Selecao.Domain.Enums.OperacaoDoHistoricoDoDocumento;

/// <summary>O que o reenvio registra quando a correção troca, retira ou inclui arquivo da inscrição enviada (ADR-0141).</summary>
[Collection(ColecaoInstantesEmResiduo.Name)]
public sealed class HistoricoDosDocumentosDaCorrecaoEndpointTests(InstantesEmResiduoFixture fixture)
{
    private readonly ApoioDaInscricaoEnviadaNoEndpoint _apoio = new(fixture);

    [Theory(DisplayName = "Trocar o arquivo registra o anterior como substituído e o novo como enviado, também depois do fim de um prazo reaberto")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Reenvio_ArquivoTrocado_RegistraSubstituicaoEEnvio(bool jaApresentado)
    {
        (Guid processo, Guid exigencia) = await _apoio.PrepararInscricaoEnviadaAsync();
        Guid original = _apoio.ArquivoEnviado(processo);
        if (jaApresentado) await AlterarArquivoAsync(original, a => a.ApresentarNoFimDoPrazo(fixture.Factory.Relogio.GetUtcNow()));
        Guid novo = await _apoio.IniciarEConfirmarCorrecaoAsync(processo, exigencia);
        await _apoio.VerificarArquivoAsync(novo);
        await RetirarAsync(processo, original);

        await EnviarAsync(processo);

        (await HistoricoAsync(processo)).Should().BeEquivalentTo([(original, Enviado), (original, Substituido), (novo, Enviado)]);
        (await ExisteAsync(original)).Should().Be(jaApresentado);
    }

    [Fact(DisplayName = "Trocar o arquivo por outro de conteúdo idêntico registra a troca, cada arquivo pelo seu identificador")]
    public async Task Reenvio_ArquivoIdentico_RegistraATroca()
    {
        (Guid processo, Guid exigencia) = await _apoio.PrepararInscricaoEnviadaAsync();
        Guid original = _apoio.ArquivoEnviado(processo);
        Guid novo = await _apoio.IniciarEConfirmarCorrecaoAsync(processo, exigencia);
        await AlterarArquivoAsync(novo, a => a.RegistrarVerificado(1024, ApoioDaInscricaoEnviadaNoEndpoint.HashDoArquivo(original), FormatoPermitido.Pdf).Should().BeTrue());
        await RetirarAsync(processo, original);

        await EnviarAsync(processo);

        (await HistoricoAsync(processo)).Should().BeEquivalentTo([(original, Enviado), (original, Substituido), (novo, Enviado)]);
    }

    [Fact(DisplayName = "Incluir um arquivo registra só o novo")]
    public async Task Reenvio_ArquivoIncluido_RegistraSoONovo()
    {
        (Guid processo, Guid exigencia) = await _apoio.PrepararInscricaoEnviadaAsync();
        Guid original = _apoio.ArquivoEnviado(processo);
        Guid novo = await _apoio.IniciarEConfirmarCorrecaoAsync(processo, exigencia);
        await _apoio.VerificarArquivoAsync(novo);

        await EnviarAsync(processo);

        (await HistoricoAsync(processo)).Should().BeEquivalentTo([(original, Enviado), (novo, Enviado)]);
    }

    [Fact(DisplayName = "Retirar um arquivo sem pôr outro registra a remoção")]
    public async Task Reenvio_ArquivoRetirado_RegistraRemocao()
    {
        (Guid processo, _) = await _apoio.PrepararInscricaoEnviadaAsync(arquivos: 2);
        IReadOnlyList<Guid> enviados = _apoio.ArquivosEnviados(processo);
        await RetirarAsync(processo, enviados[0]);

        await EnviarAsync(processo);

        (await HistoricoAsync(processo)).Should().BeEquivalentTo([(enviados[0], Enviado), (enviados[1], Enviado), (enviados[0], Removido)]);
    }

    [Fact(DisplayName = "A correção que a pessoa não enviou não registra nada")]
    public async Task CorrecaoNaoEnviada_NaoRegistra()
    {
        (Guid processo, Guid exigencia) = await _apoio.PrepararInscricaoEnviadaAsync();
        Guid original = _apoio.ArquivoEnviado(processo);
        await _apoio.VerificarArquivoAsync(await _apoio.IniciarEConfirmarCorrecaoAsync(processo, exigencia));

        await RetirarAsync(processo, original);

        (await HistoricoAsync(processo)).Should().BeEquivalentTo([(original, Enviado)]);
    }

    private async Task RetirarAsync(Guid processo, Guid arquivo)
    {
        using HttpResponseMessage retirada = await _apoio.RetirarAsync(processo, arquivo);
        retirada.StatusCode.Should().Be(HttpStatusCode.NoContent, await retirada.Content.ReadAsStringAsync());
    }

    private async Task AlterarArquivoAsync(Guid arquivoId, Action<ArquivoDaApresentacao> alterar)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        alterar(await db.ArquivosDaApresentacao.SingleAsync(a => a.Id == arquivoId));
        await db.SaveChangesAsync();
    }

    private async Task EnviarAsync(Guid processo)
    {
        using HttpResponseMessage leitura = await _apoio.Processo.EnviarComoCandidatoAsync(HttpMethod.Get, processo, null, true);
        using JsonDocument json = JsonDocument.Parse(await leitura.Content.ReadAsStringAsync());
        object pedido = InscricaoPelaBordaDeTeste.PedidoDeEnvio(json.RootElement);
        await using WebApplicationFactory<HostAssemblyMarker> host = _apoio.HostComGeoQueConfirma();
        using HttpResponseMessage envio = await _apoio.Processo.EnviarComoCandidatoAsync(HttpMethod.Post, processo, pedido, true, leitura.Headers.ETag!.Tag, "/envio", host);
        envio.StatusCode.Should().Be(HttpStatusCode.OK, await envio.Content.ReadAsStringAsync());
    }

    private async Task<bool> ExisteAsync(Guid arquivoId)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        return await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().ArquivosDaApresentacao.AnyAsync(a => a.Id == arquivoId);
    }

    private async Task<List<(Guid Arquivo, OperacaoDoHistoricoDoDocumento Operacao)>> HistoricoAsync(Guid processo)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Guid inscricao = await db.Inscricoes.Where(i => i.ProcessoSeletivoId == processo).Select(static i => i.Id).SingleAsync();
        List<HistoricoDoDocumento> registros = await db.Set<HistoricoDoDocumento>().AsNoTracking().Where(h => h.InscricaoId == inscricao).ToListAsync();
        return [.. registros.Select(static h => (h.ArquivoId, h.Operacao))];
    }
}
