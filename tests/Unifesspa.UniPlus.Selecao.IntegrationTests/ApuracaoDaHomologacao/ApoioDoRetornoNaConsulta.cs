namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ApuracaoDaHomologacao;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

internal sealed class ApoioDoRetornoNaConsulta(CenarioDaConsultaComPostgres cenario)
{
    private static readonly DateTimeOffset EnvioEm = new(2026, 2, 1, 0, 0, 0, TimeSpan.Zero);

    public async Task<GeracaoDeEnvioAoInep> EnviarAsync(params Guid[] inscricoes)
    {
        GeracaoDeEnvioAoInep envio = GeracaoDeEnvioAoInep.Registrar(
            new(cenario.Processo.ProcessoId, cenario.Processo.EtapaDoEnemId, LotesDoEnemDeTeste.Edicao), cenario.Ato.Origem,
            "INEP_ENVIO", "v1", LotesDoEnemDeTeste.Hash, new("conta-ficticia", null, EnvioEm), inscricoes);
        cenario.Banco.GeracoesDeEnvioAoInep.Add(envio);
        await cenario.Banco.SaveChangesAsync();
        cenario.Banco.ChangeTracker.Clear();
        return envio;
    }

    public async Task RetirarEdicaoAsync(Guid inscricao)
    {
        await cenario.Banco.RespostasDaInscricao.Where(r => r.InscricaoId == inscricao && r.DadoCodigo == EdicoesDoEnem.Dado).ExecuteDeleteAsync();
        cenario.Banco.ChangeTracker.Clear();
    }

    public async Task ReceberAsync(GeracaoDeEnvioAoInep envio, ResultadoDoCruzamento cruzamento)
    {
        LotesDoEnemDeTeste.Escopo escopo = new(cenario.Processo.ProcessoId, cenario.Ato.VersaoConfiguracaoId,
            cenario.Processo.EtapaDoEnemId, cenario.Ato.Origem);
        LoteDeNotasDoEnem lote = LotesDoEnemDeTeste.NovoLote(escopo, cruzamento, LotesDoEnemDeTeste.Hash, EnvioEm.AddHours(1));
        LoteDeNotasDoEnemRepository repositorio = new(cenario.Banco, cenario.Servicos.GetRequiredService<IUniPlusEncryptionService>(), new());
        await repositorio.AdicionarAsync(lote);
        cenario.Banco.RecebimentosDePartesDoEnvio.Add(RecebimentoDeParteDoEnvio.Registrar(
            envio.Id, 1, lote.Id, new("conta-ficticia", null, EnvioEm.AddHours(2))));
        await cenario.Banco.SaveChangesAsync();
        cenario.Banco.ChangeTracker.Clear();
    }
}
