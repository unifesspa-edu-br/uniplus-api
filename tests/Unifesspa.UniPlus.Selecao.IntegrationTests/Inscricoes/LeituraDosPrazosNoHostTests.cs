namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDaInscricao;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using Wolverine;
using Wolverine.Tracking;

[Collection(EncerramentoDoPrazoNoHostColecao.Nome)]
[Trait("Category", "Integration")]
public sealed class LeituraDosPrazosNoHostTests(EncerramentoDoPrazoNoHostFixture ambiente)
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Encerrar_FalhaDepoisDaPrimeiraLeitura_IsolaERetomaSemDuplicar(bool primeiro)
    {
        CenarioDosPrazosNoHost cenario = new(ambiente.Banco);
        await cenario.PrepararAsync();
        ControleDaFalhaDeLeituraDosPrazos controle = new(cenario.ProcessoComDoisFormularios, cenario.ProcessoComUmFormulario, primeiro);
        await using CascadingApiFactory baseHost = new(ambiente.Banco.ConnectionString);
        await using WebApplicationFactory<HostAssemblyMarker> host = CriarHost(baseHost, controle);
        await using AsyncServiceScope escopo = host.Services.CreateAsyncScope();
        escopo.ServiceProvider.GetRequiredService<IEncerramentoDoPrazoRepository>().Should().BeOfType<RepositorioComFalhaDeLeituraDosPrazos>();
        await ConferirFalhaERecuperacaoAsync(host, controle, cenario);
    }

    private async Task ConferirFalhaERecuperacaoAsync(WebApplicationFactory<HostAssemblyMarker> host, ControleDaFalhaDeLeituraDosPrazos controle, CenarioDosPrazosNoHost cenario)
    {
        string[] chavesA = await ChavesAsync([cenario.InscricaoDoProcesso]);
        string[] chavesB = await ChavesAsync([cenario.Outro.InscricaoId]);
        string antes = await EstadoAsync(cenario.PreenchimentosDoProcesso, [cenario.InscricaoDoProcesso], chavesA);
        ITrackedSession falha = await ExecutarAsync(host);
        controle.PrimeiraEncontrou.Should().BeTrue();
        controle.FalhaOcorreu.Should().BeTrue();
        controle.Consultas.Should().BeEquivalentTo(["INSCRICAO", "COMPLEMENTO_DA_INSCRICAO"]);
        ConferirMensagens(falha, cenario);
        (await EstadoAsync(cenario.PreenchimentosDoProcesso, [cenario.InscricaoDoProcesso], chavesA)).Should().Be(antes);
        await ConferirAusenciaAsync(cenario.InscricaoDoProcesso);
        await ConferirEncerradosAsync([cenario.PreenchimentoDoOutroProcesso]);
        await ConferirOutroAsync(cenario.Outro);
        await ConferirRecuperacaoAsync(host, controle, cenario, [.. chavesA, .. chavesB]);
    }

    private async Task ConferirRecuperacaoAsync(WebApplicationFactory<HostAssemblyMarker> host, ControleDaFalhaDeLeituraDosPrazos controle, CenarioDosPrazosNoHost cenario, string[] chaves)
    {
        controle.Desativar();
        // Dois formulários da mesma inscrição disputam a revisão dela: o que perde fica para a execução seguinte.
        foreach (Guid _ in cenario.PreenchimentosDoProcesso)
            await ExecutarAsync(host);
        await ConferirEncerradosAsync(cenario.PreenchimentosDoProcesso);
        await ConferirAusenciaAsync(cenario.InscricaoDoProcesso);
        await ConferirOutroAsync(cenario.Outro);
        Guid[] todos = [.. cenario.PreenchimentosDoProcesso, cenario.PreenchimentoDoOutroProcesso];
        string concluido = await EstadoAsync(todos, [cenario.InscricaoDoProcesso, cenario.Outro.InscricaoId], chaves);
        await ExecutarAsync(host);
        (await EstadoAsync(todos, [cenario.InscricaoDoProcesso, cenario.Outro.InscricaoId], chaves)).Should().Be(concluido);
    }

    private static void ConferirMensagens(ITrackedSession sessao, CenarioDosPrazosNoHost cenario)
    {
        sessao.Sent.MessagesOf<EncerrarPrazoDoPreenchimentoCommand>().Should().NotContain(c => cenario.PreenchimentosDoProcesso.Contains(c.PreenchimentoId));
        sessao.Received.MessagesOf<EncerrarPrazoDoPreenchimentoCommand>().Should().NotContain(c => cenario.PreenchimentosDoProcesso.Contains(c.PreenchimentoId));
        sessao.Executed.MessagesOf<EncerrarPrazoDoPreenchimentoCommand>().Should().NotContain(c => cenario.PreenchimentosDoProcesso.Contains(c.PreenchimentoId));
        sessao.Scheduled.MessagesOf<EncerrarPrazoDoPreenchimentoCommand>().Should().NotContain(c => cenario.PreenchimentosDoProcesso.Contains(c.PreenchimentoId));
        sessao.Executed.MessagesOf<EncerrarPrazoDoPreenchimentoCommand>().Should().Contain(c => c.PreenchimentoId == cenario.PreenchimentoDoOutroProcesso);
    }

    private static WebApplicationFactory<HostAssemblyMarker> CriarHost(CascadingApiFactory host, ControleDaFalhaDeLeituraDosPrazos controle) =>
        host.WithWebHostBuilder(builder => builder.ConfigureTestServices(servicos =>
        {
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<TimeProvider>(new FakeTimeProvider(CenarioDosPrazosNoHost.Agora)));
            EncerramentoDoPrazoNoHostFixture.ConfigurarFalha(servicos, controle);
        }));

    private static async Task<ITrackedSession> ExecutarAsync(WebApplicationFactory<HostAssemblyMarker> host)
    {
        await using AsyncServiceScope escopo = host.Services.CreateAsyncScope();
        IMessageBus bus = escopo.ServiceProvider.GetRequiredService<IMessageBus>();
        return await host.Services.GetRequiredService<IHost>().TrackActivity().IncludeExternalTransports().Timeout(TimeSpan.FromSeconds(30))
            .ExecuteAndWaitAsync(_ => InvocarAsync(bus));
    }

    private static async Task InvocarAsync(IMessageBus bus) =>
        await bus.InvokeAsync(new EncerrarPrazosVencidosCommand());

    private async Task ConferirOutroAsync(CenarioDoEncerramentoDoPrazo outro)
    {
        await using UniPlusDbContext db = ambiente.Banco.CreateDbContext();
        (await db.ArquivosDaApresentacao.SingleAsync(a => a.Id == outro.ApresentadoId)).ApresentadoEm.Should().Be(CenarioDoEncerramentoDoPrazo.Fim);
        (await db.ArquivosDaApresentacao.SingleAsync(a => a.Id == outro.ForaDoComprovanteId)).ApresentadoEm.Should().BeNull();
        ArquivoDaApresentacao removido = await db.ArquivosDaApresentacao.SingleAsync(a => a.Id == outro.RemovidoId);
        removido.ApresentadoEm.Should().BeNull();
        removido.ApresentacaoId.Should().NotBeNull();
        ArquivoDaApresentacao retirado = await db.ArquivosDaApresentacao.SingleAsync(a => a.Id == outro.RetiradoId);
        retirado.Situacao.Should().Be(Unifesspa.UniPlus.Selecao.Domain.Enums.SituacaoDoArquivoDoCandidato.Verificado);
        retirado.ApresentacaoId.Should().NotBeNull();
        (await db.ArquivosAApagar.AnyAsync(a => a.ObjectKey == ArquivoDaApresentacao.ChaveDefinitivaDe(outro.RemovidoId))).Should().BeFalse();
        (await db.Set<HistoricoDoDocumento>().AnyAsync(h => h.InscricaoId == outro.InscricaoId)).Should().BeFalse();
    }

    private async Task ConferirEncerradosAsync(Guid[] ids)
    {
        await using UniPlusDbContext db = ambiente.Banco.CreateDbContext();
        List<PreenchimentoDoFormularioRecord> preenchimentos = await db.PreenchimentosDoFormulario.Where(p => ids.Contains(p.Id)).ToListAsync();
        preenchimentos.Should().HaveCount(ids.Length);
        foreach (PreenchimentoDoFormularioRecord preenchimento in preenchimentos)
        {
            Guid processo = await db.Inscricoes.Where(i => i.Id == preenchimento.InscricaoId).Select(i => i.ProcessoSeletivoId).SingleAsync();
            Result<IReadOnlyDictionary<CodigoDoFormulario, JanelaDeTempo>> prazos = await new PrazoDoFormularioResolver(ProcessoSeletivoRepositoryDeTeste.Criar(db), CenarioDeInscricaoPublicada.RegistroCodecs).PrazosAsync(processo, CancellationToken.None);
            prazos.IsSuccess.Should().BeTrue();
            preenchimento.PrazoEncerradoNoFim.Should().Be(prazos.Value!.Single(p => p.Key.Valor == preenchimento.FormularioCodigo).Value.Fim);
        }
    }

    private async Task<string[]> ChavesAsync(Guid[] inscricoes)
    {
        await using UniPlusDbContext db = ambiente.Banco.CreateDbContext();
        List<ArquivoDaApresentacao> arquivos = await db.ArquivosDaApresentacao.Where(a => inscricoes.Contains(a.InscricaoId)).ToListAsync();
        return [.. arquivos.SelectMany(a => new string?[] { a.ObjectKey, a.ChaveDefinitivaPrevista, a.ChaveDefinitiva }).OfType<string>().Distinct(StringComparer.Ordinal)];
    }

    private async Task ConferirAusenciaAsync(Guid inscricao)
    {
        await using UniPlusDbContext db = ambiente.Banco.CreateDbContext();
        (await db.ApresentacoesDeDocumento.AnyAsync(d => d.InscricaoId == inscricao)).Should().BeFalse();
        (await db.ArquivosDaApresentacao.AnyAsync(a => a.InscricaoId == inscricao)).Should().BeFalse();
        (await db.Set<HistoricoDoDocumento>().AnyAsync(h => h.InscricaoId == inscricao)).Should().BeFalse();
    }

    private async Task<string> EstadoAsync(Guid[] ids, Guid[] inscricoes, string[] chaves)
    {
        await using UniPlusDbContext db = ambiente.Banco.CreateDbContext();
        List<PreenchimentoDoFormularioRecord> preenchimentos = await db.PreenchimentosDoFormulario.Where(p => ids.Contains(p.Id)).OrderBy(p => p.Id).ToListAsync();
        preenchimentos.Select(p => p.Id).Should().BeEquivalentTo(ids);
        preenchimentos.Select(p => p.InscricaoId).Distinct().Should().BeEquivalentTo(inscricoes);
        var revisoes = await db.Inscricoes.Where(i => inscricoes.Contains(i.Id)).OrderBy(i => i.Id).Select(i => new { i.Id, i.Revisao }).ToListAsync();
        var arquivos = await db.ArquivosDaApresentacao.Where(a => inscricoes.Contains(a.InscricaoId)).OrderBy(a => a.Id).Select(a => new { a.Id, a.InscricaoId, a.ApresentadoEm, a.ApresentacaoId, a.ApresentacaoDaCorrecaoPendenteId, a.Situacao }).ToListAsync();
        var documentos = await db.ApresentacoesDeDocumento.Where(d => inscricoes.Contains(d.InscricaoId)).OrderBy(d => d.Id).Select(d => new { d.Id, d.InscricaoId, d.PreenchimentoId, d.ExigenciaId, d.RecursoId }).ToListAsync();
        var historico = await db.Set<HistoricoDoDocumento>().Where(h => inscricoes.Contains(h.InscricaoId)).OrderBy(h => h.Id).Select(h => new { h.Id, h.InscricaoId, h.PreenchimentoId, h.DocumentoId, h.ArquivoId, h.Operacao }).ToListAsync();

        var apagar = await db.ArquivosAApagar.Where(a => chaves.Contains(a.ObjectKey)).OrderBy(a => a.ObjectKey).Select(a => new { a.Id, a.ObjectKey }).ToListAsync();
        revisoes.Select(i => i.Id).Should().BeEquivalentTo(inscricoes);
        var marcas = preenchimentos.Select(p => new { p.Id, p.InscricaoId, p.FormularioCodigo, p.Situacao, p.EnviadoEm, p.PrazoEncerradoNoFim, p.VersaoConfiguracaoId, p.ConvocacaoId }).ToArray();
        return JsonSerializer.Serialize(new { marcas, revisoes, documentos, arquivos, historico, apagar });
    }
}
