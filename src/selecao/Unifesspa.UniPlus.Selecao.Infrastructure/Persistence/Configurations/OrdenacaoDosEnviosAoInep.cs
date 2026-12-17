namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

internal static class OrdenacaoDosEnviosAoInep
{
    public static IOrderedQueryable<GeracaoDeEnvioAoInep> PorMaisRecente(this IQueryable<GeracaoDeEnvioAoInep> envios) =>
        envios.OrderByDescending(envio => EF.Property<long>(envio, GeracaoDeEnvioAoInepConfiguration.OrdemDeRegistro));

    public static IQueryable<GeracaoDeEnvioAoInep> DaEdicao(
        this IQueryable<GeracaoDeEnvioAoInep> envios, Guid processoSeletivoId, Guid etapaProcessoId, string edicaoCodigo) =>
        envios.Where(envio => envio.ProcessoSeletivoId == processoSeletivoId
            && envio.EtapaProcessoId == etapaProcessoId && envio.EdicaoCodigo == edicaoCodigo);
}
