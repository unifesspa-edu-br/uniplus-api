namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

/// <summary>
/// A leitura das chamadas do Ingresso no host de teste: devolve as que encaminharam convocações às bancas, com o envio dos documentos
/// terminado anteontem. O teste grava os encaminhamentos sem passar pela publicação da chamada.
/// </summary>
/// <remarks>
/// Os testes movem o início da sessão para pouco antes de agora, o que logo depois da meia-noite cai no dia anterior. Com o envio
/// terminado anteontem, esse dia ainda é permitido.
/// </remarks>
internal sealed class EnvioTerminadoAnteontem(Func<UniPlusDbContext> criarContexto) : IChamadasPublicadasReader
{
    public async Task<IReadOnlyList<ChamadaPublicadaView>> DoProcessoAsync(Guid processoSeletivoId, CancellationToken cancellationToken)
    {
        DateTimeOffset fim = Fim;
        await using UniPlusDbContext contexto = criarContexto();
        var encaminhadas = await contexto.EncaminhamentosDaConvocacao.AsNoTracking()
            .Where(encaminhamento => encaminhamento.ProcessoSeletivoId == processoSeletivoId)
            .Select(encaminhamento => new { encaminhamento.ChamadaId, encaminhamento.VersaoConfiguracaoId })
            .Distinct().ToListAsync(cancellationToken);
        if (encaminhadas.Count == 0)
        {
            return [];
        }

        string fase = await ChaveDaFaseAsync(contexto, processoSeletivoId, cancellationToken);
        return [.. encaminhadas.Select(encaminhada => new ChamadaPublicadaView(encaminhada.ChamadaId,
            EncaminhamentosDeTeste.NumeroDaChamadaDeTeste.Valor, fase, encaminhada.VersaoConfiguracaoId, fim.AddDays(-5), fim.AddDays(-5), fim, Excluida: false))];
    }

    /// <summary>Quando o envio terminou.</summary>
    internal static DateTimeOffset Fim => DateTimeOffset.UtcNow.AddDays(-2);

    /// <summary>A chave da única fase do processo do cenário, que a versão publicada repete.</summary>
    internal static async Task<string> ChaveDaFaseAsync(UniPlusDbContext contexto, Guid processoId, CancellationToken cancellationToken) =>
        (await contexto.Set<FaseCronograma>().AsNoTracking().SingleAsync(fase => fase.ProcessoSeletivoId == processoId, cancellationToken)).Chave.Valor;
}
