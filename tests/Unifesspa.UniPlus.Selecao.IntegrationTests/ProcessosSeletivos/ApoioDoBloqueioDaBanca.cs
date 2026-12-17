namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

using Npgsql;

using NSubstitute;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

internal static class ApoioDoBloqueioDaBanca
{
    internal static ComposicaoDaBancaRepository Repositorio(TransacaoQueRetemBloqueios transacao, TimeSpan espera) =>
        new(transacao.Contexto, Substitute.For<IUniPlusEncryptionService>(),
            Options.Create(new TravaDoProcessoOptions { EsperaMaxima = espera }));

    internal static async Task AguardarBloqueioAsync(string conexaoDoBanco, UniPlusDbContext contexto, int intervaloEmMilissegundos = 25)
    {
        int identificador = ((NpgsqlConnection)contexto.Database.GetDbConnection()).ProcessID;
        await SessaoEsperandoBloqueio.AguardarAsync(conexaoDoBanco, identificador, intervaloEmMilissegundos);
    }

    internal static Task<ComposicaoDaBanca?> ObterParaMutacaoAsync(ComposicaoDaBancaRepository repositorio, ProcessoSeletivo processo) =>
        repositorio.ObterParaMutacaoAsync(processo.Id, processo.CronogramaFases.Single().Id, null, CenarioDeDesignacaoEmBanca.Banca(processo), default);
}
