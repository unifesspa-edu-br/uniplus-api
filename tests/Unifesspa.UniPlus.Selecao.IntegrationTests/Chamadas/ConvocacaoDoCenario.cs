namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Chamadas;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Publicacoes.Contracts;
using Unifesspa.UniPlus.Publicacoes.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

/// <summary>O ato de convocação de um processo com fase em chamadas: o que o pedido leva e o que ficou gravado dele.</summary>
internal sealed class ConvocacaoDoCenario(IServiceProvider servicos, Guid processoId, Guid faseId, Guid documentoId)
{
    public const string TipoDoAto = "CONVOCACAO";

    /// <summary>O PDF já enviado para a fase e confirmado que o pedido do cenário usa no ato.</summary>
    public Guid DocumentoId { get; } = documentoId;

    private static DateOnly DataDoAto => DateOnly.FromDateTime(CenarioDaPublicacaoDeChamada.Agora.UtcDateTime);

    public static async Task<ConvocacaoDoCenario> PrepararAsync(IServiceProvider servicos, Guid processoId, Guid faseId) =>
        new(servicos, processoId, faseId, await DocumentoDaFaseNoBanco.GravarConfirmadoAsync(servicos, processoId, faseId));

    /// <summary>Os dados do ato no pedido de publicação da chamada.</summary>
    public static object Ato(Guid documentoPrincipalId) => new
    {
        numero = "9/2026",
        dataDoAto = DataDoAto,
        assinante = "Diretor do CEPS",
        documentoPrincipalId,
        anexos = Array.Empty<object>(),
    };

    /// <summary>Os atos de convocação que a Seleção guarda do processo.</summary>
    public async Task<List<AtoDoProcesso>> PublicadasAsync()
    {
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        return await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().AtosDoProcesso
            .AsNoTracking()
            .Where(ato => ato.ProcessoSeletivoId == processoId && ato.TipoCodigo == TipoDoAto)
            .ToListAsync();
    }

    /// <summary>O que as três gravações da convocação deixaram: o ato na Seleção, o do registro central e a entrada na divulgação.</summary>
    public async Task<(int NaSelecao, int NoRegistroCentral, int NaDivulgacao)> ContarAsync()
    {
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        CertameDivulgado divulgado = await db.CertamesDivulgados.AsNoTracking().SingleAsync(certame => certame.Id == processoId);
        List<Guid> edital = await db.VersoesConfiguracao.AsNoTracking()
            .Where(versao => versao.ProcessoSeletivoId == processoId).Select(versao => versao.AtoCriadorId).ToListAsync();
        int central = await db.Set<AtoNormativo>().AsNoTracking()
            .CountAsync(ato => ato.TipoCodigo == TipoDoAto && ato.Vinculos.Any(vinculo => vinculo.EntidadeId == processoId));

        return ((await PublicadasAsync()).Count, central, divulgado.AtosDivulgados.Count(ato => !edital.Contains(ato.AtoId)));
    }

    /// <summary>Registra e grava, pela porta que o Ingresso usa, o ato de uma chamada já gravada, com um documento novo.</summary>
    public async Task RegistrarAsync(Guid chamadaId, Guid versaoId)
    {
        Guid documento = await DocumentoDaFaseNoBanco.GravarConfirmadoAsync(servicos, processoId, faseId);
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        Result<IReadOnlyList<object>> registrado = await escopo.ServiceProvider.GetRequiredService<IAtoDaChamada>().RegistrarAsync(
            new PedidoDoAtoDaChamada(processoId, faseId, "10/2026", DataDoAto, "Diretor do CEPS", documento, []), chamadaId, versaoId);
        registrado.Errors.Should().BeEmpty();
        await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().SaveChangesAsync();
    }

    /// <summary>A rota que publica o item da convocação, e que também recebe a correção dela.</summary>
    public async Task<string> RotaDoItemAsync()
    {
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        Guid item = await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().ProcessosSeletivos.AsNoTracking()
            .Where(processo => processo.Id == processoId)
            .SelectMany(processo => processo.CronogramaFases)
            .SelectMany(fase => fase.Produtos)
            .Where(produto => produto.AtoCodigo == TipoDoAto)
            .Select(produto => produto.Id)
            .SingleAsync();

        return $"/api/selecao/processos-seletivos/{processoId}/produtos-previstos/{item}/publicacoes";
    }

    /// <summary>O pedido da rota do item; com o ato corrigido, é uma errata, e leva um documento novo.</summary>
    public async Task<object> PedidoDoItemAsync(Guid? atoCorrigidoId = null) => new
    {
        dataDoAto = DataDoAto,
        assinante = "Diretor do CEPS",
        documentoPrincipalId = atoCorrigidoId is null
            ? DocumentoId
            : await DocumentoDaFaseNoBanco.GravarConfirmadoAsync(servicos, processoId, faseId),
        atoCorrigidoId,
        motivoDaCorrecao = atoCorrigidoId is null ? null : "Horário do envio trocado.",
    };
}
