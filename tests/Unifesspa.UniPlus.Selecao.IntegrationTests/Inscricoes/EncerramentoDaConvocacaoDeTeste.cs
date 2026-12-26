namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Ingresso.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDaInscricao;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using Wolverine;

using static DocumentosDaConvocacaoPelaBordaDeTeste;
using static ProcessoComHabilitacaoDeTeste;

/// <summary>O host que os testes do fim do prazo nas convocações dividem, descartado no fim da classe.</summary>
public sealed class HostDoFimDoPrazoNasConvocacoes(CascadingFixture fixture) : IAsyncLifetime
{
    internal HostDaCandidataDeTeste Host { get; } = new(fixture);

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync() => await Host.DisposeAsync();
}

/// <summary>Os passos do encerramento do prazo sobre as convocações de uma candidata. Pessoas fictícias.</summary>
internal static class EncerramentoDaConvocacaoDeTeste
{
    /// <summary>Convoca na ampla concorrência, em que só o RG é pedido, anexa e envia; devolve a convocação e o arquivo enviado.</summary>
    internal static async Task<(Guid Convocacao, Guid Arquivo)> ConvocarEEnviarAsync(CandidataInscritaDeTeste candidata)
    {
        Guid convocacao = (await candidata.ConvocarAsync("AC", candidata.InscricaoId))[0];
        Guid arquivo = (await AnexarVerificadoAsync(candidata, convocacao, DocumentoDeTodos)).Arquivo;
        await EnviarAsync(candidata, convocacao);
        return (convocacao, arquivo);
    }

    internal static async Task EnviarAsync(CandidataInscritaDeTeste candidata, Guid convocacao) =>
        await EnviarAceitoAsync(candidata, convocacao, await ETagAsync(candidata, convocacao));

    /// <summary>Encerra, um por vez, os envios do processo cujo prazo terminou, e devolve quantos havia.</summary>
    internal static async Task<int> EncerrarAsync(CandidataInscritaDeTeste candidata, IServiceProvider? servicos = null)
    {
        IReadOnlyList<EnvioAEncerrar> envios = await PendentesAsync(candidata);
        foreach (EnvioAEncerrar envio in envios)
        {
            await using AsyncServiceScope escopo = (servicos ?? candidata.Servicos).CreateAsyncScope();
            await escopo.ServiceProvider.GetRequiredService<IMessageBus>()
                .InvokeAsync(new EncerrarPrazoDoPreenchimentoCommand(envio.PreenchimentoId, envio.Fim));
        }

        return envios.Count;
    }

    internal static async Task<IReadOnlyList<EnvioAEncerrar>> PendentesAsync(CandidataInscritaDeTeste candidata)
    {
        await using AsyncServiceScope escopo = candidata.Servicos.CreateAsyncScope();
        DateTimeOffset agora = escopo.ServiceProvider.GetRequiredService<TimeProvider>().GetUtcNow();
        return await escopo.ServiceProvider.GetRequiredService<PrazosAEncerrarDasConvocacoes>()
            .ListarAsync(candidata.Processo.Id, agora, limitePorFormulario: 100, CancellationToken.None);
    }

    internal static async Task LimparArquivosAsync(CandidataInscritaDeTeste candidata)
    {
        await using AsyncServiceScope escopo = candidata.Servicos.CreateAsyncScope();
        await escopo.ServiceProvider.GetRequiredService<RemocaoDeArquivosPendentesVencidos>().ExecutarAsync(CancellationToken.None);
    }

    /// <summary>Os arquivos da inscrição marcados como apresentados, com o instante da marca.</summary>
    internal static async Task<IReadOnlyDictionary<Guid, DateTimeOffset>> MarcadosAsync(CandidataInscritaDeTeste candidata) =>
        (await candidata.ConsultarAsync(db => db.ArquivosDaApresentacao.AsNoTracking()
            .Where(a => a.InscricaoId == candidata.InscricaoId && a.ApresentadoEm != null).ToListAsync()))
        .ToDictionary(static a => a.Id, static a => a.ApresentadoEm!.Value);

    internal static Task<ArquivoDaApresentacao?> ArquivoAsync(CandidataInscritaDeTeste candidata, Guid arquivo) =>
        candidata.ConsultarAsync(db => db.ArquivosDaApresentacao.AsNoTracking().SingleOrDefaultAsync(a => a.Id == arquivo));

    /// <summary>O fim com que cada envio de formulário da convocação foi encerrado.</summary>
    internal static Task<DateTimeOffset?> EncerradoEmAsync(CandidataInscritaDeTeste candidata, Guid convocacao) =>
        candidata.ConsultarAsync(db => db.PreenchimentosDoFormulario.Where(p => p.ConvocacaoId == convocacao)
            .Select(static p => p.PrazoEncerradoNoFim).SingleAsync());

    /// <summary>Adia o fim do envio da chamada que convocou, ainda dentro do prazo dela.</summary>
    internal static Task<int> AdiarAsync(CandidataInscritaDeTeste candidata, Guid convocacao, DateTimeOffset novoFim) =>
        candidata.ConsultarAsync(async db =>
        {
            Chamada chamada = await db.Set<Chamada>().SingleAsync(c => c.Convocacoes.Any(item => item.Id == convocacao));
            Result<ProrrogacaoDaChamada> adiamento = chamada.Prorrogar(novoFim, "Instabilidade no sistema", "conta-da-equipe", null, InicioDoEnvio);
            adiamento.IsSuccess.Should().BeTrue();
            db.Set<ProrrogacaoDaChamada>().Add(adiamento.Value!);
            return await db.SaveChangesAsync();
        });

    internal static Task<int> ExcluirChamadasAsync(CandidataInscritaDeTeste candidata) => candidata.ConsultarAsync(db =>
        db.Set<Chamada>().Where(c => c.ProcessoSeletivoId == candidata.Processo.Id).ExecuteUpdateAsync(static dados => dados
            .SetProperty(static c => c.IsDeleted, true)
            .SetProperty(static c => c.DeletedAt, InicioDoEnvio)
            .SetProperty(static c => c.DeletedBy, "conta-da-equipe")));
}
