namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

internal static class OrdenacaoDosEnviosAoInep
{
    public static IOrderedQueryable<GeracaoDeEnvioAoInep> PorMaisRecente(this IQueryable<GeracaoDeEnvioAoInep> envios) =>
        envios.OrderByDescending(envio => EF.Property<long>(envio, GeracaoDeEnvioAoInepConfiguration.OrdemDeRegistro));
}
