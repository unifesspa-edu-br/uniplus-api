namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas;

using System.Text;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

public sealed partial class RegistroDePresencaEndpointTests
{
    // O registro corrigido continua no banco, e a justificativa não se lê nele.
    private static async Task ConferirHistoricoAsync(AgendaPelaRotaDeTeste agenda, Guid participacao, Guid motivo)
    {
        List<PresencaNaSessao> registros = await agenda.Cenario.Contexto.PresencasNaSessao.AsNoTracking()
            .Where(registro => registro.ParticipacaoId == participacao).OrderBy(registro => registro.Numero).ToListAsync();
        registros.Select(static registro => registro.Numero).Should().Equal(1, 2);
        foreach (PresencaNaSessao registro in registros)
        {
            registro.SituacaoCifrada.Should().NotBeEmpty();
            registro.SituacaoHmac.Should().NotBeEmpty();
            string bytes = Encoding.UTF8.GetString(registro.SituacaoCifrada);
            bytes.Should().NotContain(Presente).And.NotContain(Falta).And.NotContain(motivo.ToString());
        }
        await ConferirSituacoesDoHistoricoAsync(agenda, registros, motivo);
        registros[0].Justificativa.Should().BeNull();
        Encoding.UTF8.GetString(registros[1].Justificativa!.ParaBytes()).Should().NotContain("Registro feito");
    }

    private static async Task ConferirSituacoesDoHistoricoAsync(
        AgendaPelaRotaDeTeste agenda, List<PresencaNaSessao> registros, Guid motivo)
    {
        await using AsyncServiceScope escopo = agenda.Servicos.CreateAsyncScope();
        SituacaoGuardadaDaPresenca guarda = new(escopo.ServiceProvider.GetRequiredService<IUniPlusEncryptionService>(),
            escopo.ServiceProvider.GetRequiredService<IUniPlusBlindIndexService>());
        foreach (PresencaNaSessao registro in registros)
            await guarda.RestaurarAsync(registro, CancellationToken.None);
        (registros[0].Situacao, registros[0].MotivoId).Should().Be((SituacaoDaPresenca.Presente, (Guid?)null));
        (registros[1].Situacao, registros[1].MotivoId).Should().Be((SituacaoDaPresenca.Falta, (Guid?)motivo));
    }
}
