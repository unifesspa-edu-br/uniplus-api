namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

using Outbox.Cascading;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;

internal sealed class ApoioDaRetificacaoParaNotas(CascadingFixture fixture)
{
    internal async Task RetificarAsync(Cenario cenario)
    {
        Guid processoId = cenario.Processo.ProcessoId;
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await PublicarRetificacaoComOProcessoTravadoAsync(banco, processoId);
        VersaoConfiguracao retificada = await banco.VersoesConfiguracao.AsNoTracking().Where(v => v.ProcessoSeletivoId == processoId)
            .OrderByDescending(v => v.NumeroVersao).FirstAsync();
        Guid documento = await PublicarAtoAvulsoEndpointTests.SemearDocumentoAsync(fixture.Factory, processoId, TiposDeMidiaDeArquivo.Pdf, "lista-ficticia.pdf");
        await RegistrarAtoDaRetificacaoAsync(banco, retificada, documento);
        await AguardarVigenciaAsync(retificada.VigenteAPartirDe);
    }

    private static async Task PublicarRetificacaoComOProcessoTravadoAsync(UniPlusDbContext banco, Guid processoId)
    {
        await using IDbContextTransaction transacao = await banco.Database.BeginTransactionAsync();
        ProcessoSeletivo processo = (await ProcessoSeletivoRepositoryDeTeste.Criar(banco).ObterParaRetificacaoAsync(processoId))!;
        CertameDivulgado certame = (await new CertameDivulgadoRepository(banco).ObterParaMutacaoAsync(processoId, CancellationToken.None))!;
        DadosEdital dados = DadosEdital.Criar(certame.Numero!, certame.InscricoesDe, certame.InscricoesAte, Guid.CreateVersion7()).Value!;
        await PublicacaoDoProcessoDeTeste.PublicarRetificacaoAsync(banco, processoId, processo, dados);
        await transacao.CommitAsync();
    }

    private static async Task RegistrarAtoDaRetificacaoAsync(UniPlusDbContext banco, VersaoConfiguracao retificada, Guid documento)
    {
        banco.AtosDoProcesso.Add(AtoDoProcesso.Registrar(new NovoAtoDoProcesso(
            retificada.AtoCriadorId, retificada.ProcessoSeletivoId, DadosDoAtoDeTeste.TipoRetificacao, "Retificação de teste", "1/2027",
            new DateOnly(2027, 1, 20), "Diretor do CEPS", "ceps", "ps-ficticio", documento, []), DateTimeOffset.UtcNow).Value!);
        await banco.SaveChangesAsync();
    }
}
